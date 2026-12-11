using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Worlzz.Network
{
    /// <summary>
    /// Quản lý hệ thống Mã phòng (Join Code) kết nối chơi qua Internet:
    /// - Mã hoá và giải mã địa chỉ IP + Port thành mã ngắn gọn dạng WZ-XXXX-XXXXX với kiểm tra checksum.
    /// - Tự động nhận diện Public IP qua Internet (ipify, icanhazip, aws).
    /// - Tự động gửi lệnh UPnP IGD tới Router để mở cổng 7777 UDP mà không cần người chơi cấu hình modem.
    /// - Hỗ trợ sao chép / dán mã phòng từ Clipboard tiện lợi chỉ với 1 click.
    /// </summary>
    public class RoomCodeManager : MonoBehaviour
    {
        public static RoomCodeManager Instance { get; private set; }

        // Bảng ký tự Crockford Base32 chuẩn 32 ký tự (bỏ các chữ cái dễ nhầm: I, L, O, U)
        private const string ALPHABET = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        [Header("Room State")]
        public string InternetRoomCode { get; private set; } = string.Empty;
        public string LocalRoomCode { get; private set; } = string.Empty;
        public string PublicIP { get; private set; } = string.Empty;
        public string LocalIP { get; private set; } = string.Empty;
        public ushort CurrentPort { get; private set; } = 7777;
        public bool IsUPnPSucceeded { get; private set; } = false;
        public bool IsResolvingNetwork { get; private set; } = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            LocalIP = WifiNetworkHelper.GetLocalIPAddress();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        #region 1. Room Code Encoding & Decoding (Toán mã hoá Base32 + Checksum)
        /// <summary>
        /// Mã hoá địa chỉ IPv4 và Port thành chuỗi Mã phòng 9 ký tự kèm tiền tố WZ-.
        /// Định dạng: WZ-XXXX-XXXXX (Ví dụ: WZ-8G4P-2AK7M).
        /// </summary>
        public static string EncodeRoomCode(string ipAddress, ushort port = 7777)
        {
            if (string.IsNullOrEmpty(ipAddress) || !IPAddress.TryParse(ipAddress.Trim(), out IPAddress ip))
            {
                ip = IPAddress.Loopback;
            }

            if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            byte[] bytes = ip.GetAddressBytes();
            if (bytes == null || bytes.Length != 4)
            {
                bytes = new byte[] { 127, 0, 0, 1 };
            }

            // Port delta: nếu là cổng mặc định 7777 thì delta = 0, ngược lại bù offset từ 7000
            byte portOffset = (byte)(port == 7777 ? 0 : Mathf.Clamp(port - 7000, 1, 255));

            // Checksum 5-bit để kiểm tra chính tả khi gõ mã
            byte crc = (byte)((bytes[0] ^ bytes[1] ^ bytes[2] ^ bytes[3] ^ portOffset ^ 0x5C) & 0x1F);

            // Đóng gói 45 bits: [32-bit IP] + [8-bit PortOffset] + [5-bit CRC]
            ulong packed = ((ulong)bytes[0] << 37) |
                           ((ulong)bytes[1] << 29) |
                           ((ulong)bytes[2] << 21) |
                           ((ulong)bytes[3] << 13) |
                           ((ulong)portOffset << 5) |
                           (ulong)crc;

            // Chuyển đổi 45 bits sang 9 ký tự Base32 (mỗi ký tự 5 bits)
            char[] chars = new char[9];
            for (int i = 8; i >= 0; i--)
            {
                int idx = (int)(packed & 0x1FUL) % ALPHABET.Length;
                chars[i] = ALPHABET[idx];
                packed >>= 5;
            }

            // Tạo chuỗi định dạng WZ-XXXX-XXXXX
            return $"WZ-{new string(chars, 0, 4)}-{new string(chars, 4, 5)}";
        }

        /// <summary>
        /// Giải mã chuỗi Mã phòng thành địa chỉ IP và Port.
        /// Tự động phát hiện lỗi gõ sai thông qua Checksum tích hợp.
        /// </summary>
        public static bool TryDecodeRoomCode(string roomCode, out string ipAddress, out ushort port, out string errorReason)
        {
            ipAddress = string.Empty;
            port = 7777;
            errorReason = string.Empty;

            if (string.IsNullOrWhiteSpace(roomCode))
            {
                errorReason = "Mã phòng không được để trống!";
                return false;
            }

            string trimmed = roomCode.Trim();

            // Hỗ trợ nhập trực tiếp địa chỉ IPv4 hoặc IP:Port (dùng cho LAN, Port Forward thủ công, ZeroTier/Tailscale)
            if (trimmed.Contains("."))
            {
                string hostPart = trimmed;
                ushort parsedPort = 7777;
                int colonIdx = trimmed.LastIndexOf(':');
                if (colonIdx > 0 && colonIdx < trimmed.Length - 1)
                {
                    hostPart = trimmed.Substring(0, colonIdx).Trim();
                    string portStr = trimmed.Substring(colonIdx + 1).Trim();
                    if (!ushort.TryParse(portStr, out parsedPort) || parsedPort == 0)
                    {
                        errorReason = "Số cổng (Port) không hợp lệ (1-65535)!";
                        return false;
                    }
                }

                string[] octets = hostPart.Split('.');
                if (octets.Length == 4 && IPAddress.TryParse(hostPart, out IPAddress directIp) &&
                    directIp.AddressFamily == AddressFamily.InterNetwork)
                {
                    ipAddress = directIp.ToString();
                    port = parsedPort;
                    return true;
                }
            }

            // Chuẩn hoá: Xoá tiền tố, dấu gạch nối, khoảng trắng và chuyển chữ hoa
            string clean = roomCode.Trim().ToUpperInvariant()
                .Replace("WZ-", string.Empty)
                .Replace("WZ", string.Empty)
                .Replace("-", string.Empty)
                .Replace(" ", string.Empty)
                .Replace('O', '0')
                .Replace('I', '1')
                .Replace('L', '1');

            if (clean.Length != 9)
            {
                errorReason = $"Độ dài mã phòng không đúng ({clean.Length}/9 ký tự)!";
                return false;
            }

            // Giải mã 9 ký tự Base32 sang 45 bits
            ulong packed = 0;
            for (int i = 0; i < 9; i++)
            {
                char c = clean[i];
                int val = ALPHABET.IndexOf(c);
                if (val < 0)
                {
                    errorReason = $"Ký tự '{c}' không hợp lệ trong mã phòng!";
                    return false;
                }
                packed = (packed << 5) | ((ulong)(uint)(val & 0x1F));
            }

            // Tách các thành phần dữ liệu
            byte crc = (byte)(packed & 0x1F);
            byte portOffset = (byte)((packed >> 5) & 0xFF);
            byte b3 = (byte)((packed >> 13) & 0xFF);
            byte b2 = (byte)((packed >> 21) & 0xFF);
            byte b1 = (byte)((packed >> 29) & 0xFF);
            byte b0 = (byte)((packed >> 37) & 0xFF);

            // Kiểm tra Checksum CRC
            byte expectedCrc = (byte)((b0 ^ b1 ^ b2 ^ b3 ^ portOffset ^ 0x5C) & 0x1F);
            if (crc != expectedCrc)
            {
                errorReason = "Mã phòng bị sai chính tả hoặc không tồn tại (Checksum không khớp)!";
                return false;
            }

            ipAddress = $"{b0}.{b1}.{b2}.{b3}";
            port = (ushort)(portOffset == 0 ? 7777 : (7000 + portOffset));
            return true;
        }
        #endregion

        #region 2. Public IP & UPnP NAT Traversal (Xuyên tường lửa Internet)
        /// <summary>
        /// Khởi tạo phòng chơi qua Internet: Quét IP Public, mở cổng UPnP trên Router và sinh mã phòng.
        /// </summary>
        public async Task SetupHostCodesAsync(ushort hostPort = 7777)
        {
            IsResolvingNetwork = true;
            CurrentPort = hostPort;
            LocalIP = WifiNetworkHelper.GetLocalIPAddress();
            LocalRoomCode = EncodeRoomCode(LocalIP, hostPort);

            // Mặc định ban đầu dùng IP nội bộ
            InternetRoomCode = LocalRoomCode;

            try
            {
                // 1. Quét tìm IP Public qua Internet
                string pubIp = await GetPublicIPAddressAsync();
                if (!string.IsNullOrEmpty(pubIp) && pubIp != LocalIP)
                {
                    PublicIP = pubIp;
                    InternetRoomCode = EncodeRoomCode(PublicIP, hostPort);
                    Debug.Log($"[RoomCodeManager] Đã nhận diện Public IP Internet: {PublicIP} -> Mã phòng: {InternetRoomCode}");
                }

                // 2. Tự động gửi yêu cầu mở cổng UPnP trên Router
                IsUPnPSucceeded = await RequestUPnPOpenPortAsync(hostPort);
                if (IsUPnPSucceeded)
                {
                    Debug.Log($"[RoomCodeManager] ✅ Đã mở cổng UPnP {hostPort} UDP thành công trên Router!");
                }
                else
                {
                    Debug.Log("[RoomCodeManager] Router không bật UPnP hoặc đang dùng Direct IP/VPN. Tiếp tục bình thường.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomCodeManager] Lỗi kiểm tra mạng Internet: {ex.Message}");
            }
            finally
            {
                IsResolvingNetwork = false;
            }
        }

        /// <summary>
        /// Lấy địa chỉ IP Public của máy qua các dịch vụ STUN / IP Detection uy tín.
        /// </summary>
        public static async Task<string> GetPublicIPAddressAsync()
        {
            string[] endpoints = new string[]
            {
                "https://api.ipify.org",
                "https://icanhazip.com",
                "https://checkip.amazonaws.com"
            };

            foreach (string url in endpoints)
            {
                try
                {
                    using (UnityWebRequest req = UnityWebRequest.Get(url))
                    {
                        req.timeout = 3;
                        var op = req.SendWebRequest();
                        while (!op.isDone)
                        {
                            await Task.Yield();
                        }

                        if (req.result == UnityWebRequest.Result.Success)
                        {
                            string ip = req.downloadHandler.text.Trim();
                            if (IPAddress.TryParse(ip, out _))
                            {
                                return ip;
                            }
                        }
                    }
                }
                catch
                {
                    // Thử endpoint tiếp theo nếu lỗi
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Tự động gửi lệnh UPnP IGD (SSDP M-SEARCH) tới Router gia đình để mở cổng UDP 7777.
        /// </summary>
        public static async Task<bool> RequestUPnPOpenPortAsync(ushort port = 7777)
        {
            return await Task.Run(() =>
            {
                try
                {
                    string localIp = WifiNetworkHelper.GetLocalIPAddress();
                    if (string.IsNullOrEmpty(localIp)) return false;

                    // 1. Gửi gói tin SSDP M-SEARCH broadcast trên UDP 239.255.255.250:1900
                    string query = "M-SEARCH * HTTP/1.1\r\n" +
                                   "HOST: 239.255.255.250:1900\r\n" +
                                   "ST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n" +
                                   "MAN: \"ssdp:discover\"\r\n" +
                                   "MX: 2\r\n\r\n";

                    byte[] reqData = Encoding.ASCII.GetBytes(query);
                    using (UdpClient client = new UdpClient())
                    {
                        client.EnableBroadcast = true;
                        client.Client.ReceiveTimeout = 2000;
                        client.Send(reqData, reqData.Length, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900));

                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] response = client.Receive(ref remote);
                        string respText = Encoding.ASCII.GetString(response);

                        // Tìm header LOCATION
                        string locationUrl = null;
                        foreach (string line in respText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (line.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))
                            {
                                locationUrl = line.Substring(9).Trim();
                                break;
                            }
                        }

                        if (string.IsNullOrEmpty(locationUrl)) return false;

                        // 2. Tải file XML mô tả dịch vụ từ router
                        using (WebClient wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "WorlzzGame");
                            string xml = wc.DownloadString(locationUrl);

                            string serviceType = xml.Contains("urn:schemas-upnp-org:service:WANIPConnection:1")
                                ? "urn:schemas-upnp-org:service:WANIPConnection:1"
                                : "urn:schemas-upnp-org:service:WANPPPConnection:1";

                            int sIdx = xml.IndexOf(serviceType);
                            if (sIdx == -1) return false;

                            int cIdx = xml.IndexOf("<controlURL>", sIdx);
                            int cEnd = xml.IndexOf("</controlURL>", cIdx);
                            if (cIdx == -1 || cEnd == -1) return false;

                            string controlPath = xml.Substring(cIdx + 12, cEnd - (cIdx + 12)).Trim();
                            Uri rootUri = new Uri(locationUrl);
                            Uri controlUri = new Uri(rootUri, controlPath);

                            // 3. Gửi SOAP request AddPortMapping
                            string soapBody = "<?xml version=\"1.0\"?>\r\n" +
                                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">\r\n" +
                                "<s:Body>\r\n" +
                                $"<u:AddPortMapping xmlns:u=\"{serviceType}\">\r\n" +
                                "<NewRemoteHost></NewRemoteHost>\r\n" +
                                $"<NewExternalPort>{port}</NewExternalPort>\r\n" +
                                "<NewProtocol>UDP</NewProtocol>\r\n" +
                                $"<NewInternalPort>{port}</NewInternalPort>\r\n" +
                                $"<NewInternalClient>{localIp}</NewInternalClient>\r\n" +
                                "<NewEnabled>1</NewEnabled>\r\n" +
                                "<NewPortMappingDescription>Worlzz Race Game</NewPortMappingDescription>\r\n" +
                                "<NewLeaseDuration>0</NewLeaseDuration>\r\n" +
                                "</u:AddPortMapping>\r\n" +
                                "</s:Body>\r\n" +
                                "</s:Envelope>";

                            byte[] soapBytes = Encoding.UTF8.GetBytes(soapBody);
                            HttpWebRequest httpReq = (HttpWebRequest)WebRequest.Create(controlUri);
                            httpReq.Method = "POST";
                            httpReq.ContentType = "text/xml; charset=\"utf-8\"";
                            httpReq.Headers.Add("SOAPAction", $"\"{serviceType}#AddPortMapping\"");
                            httpReq.ContentLength = soapBytes.Length;
                            httpReq.Timeout = 2500;

                            using (var stream = httpReq.GetRequestStream())
                            {
                                stream.Write(soapBytes, 0, soapBytes.Length);
                            }

                            using (var httpResp = (HttpWebResponse)httpReq.GetResponse())
                            {
                                return httpResp.StatusCode == HttpStatusCode.OK;
                            }
                        }
                    }
                }
                catch
                {
                    return false;
                }
            });
        }
        #endregion

        #region 3. Clipboard Utilities
        /// <summary>
        /// Sao chép mã phòng vào bộ nhớ tạm (Clipboard) của hệ điều hành.
        /// </summary>
        public static void CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            GUIUtility.systemCopyBuffer = text;
            Debug.Log($"[RoomCodeManager] Đã sao chép vào Clipboard: {text}");
        }

        /// <summary>
        /// Lấy chuỗi ký tự đang có trong Clipboard.
        /// </summary>
        public static string GetFromClipboard()
        {
            return GUIUtility.systemCopyBuffer?.Trim() ?? string.Empty;
        }
        #endregion
    }
}
