using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace Worlzz.Network
{
    /// <summary>
    /// Tiện ích tự động nhận diện địa chỉ IPv4 nội bộ trên mạng Wi-Fi / LAN
    /// tương thích đa nền tảng (Windows, Android, iOS, macOS).
    /// </summary>
    public static class WifiNetworkHelper
    {
        private static string cachedLocalIp = null;
        private static float lastIpCheckTime = -100f;

        /// <summary>
        /// Lấy địa chỉ IPv4 của thiết bị trên mạng Wi-Fi / LAN hiện tại.
        /// </summary>
        public static string GetLocalIPAddress(bool forceRefresh = false)
        {
            if (!forceRefresh && cachedLocalIp != null && Time.realtimeSinceStartup - lastIpCheckTime < 10f)
            {
                return cachedLocalIp;
            }

            string detectedIp = null;

            // Cách 1: Socket UDP dummy để hệ điều hành chỉ đích danh interface outbound
            try
            {
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530);
                    if (socket.LocalEndPoint is IPEndPoint endPoint)
                    {
                        string ip = endPoint.Address.ToString();
                        if (IsValidIPv4(ip))
                        {
                            detectedIp = ip;
                        }
                    }
                }
            }
            catch
            {
                // Fallback nếu không có internet gateway hoặc bị firewall
            }

            // Cách 2: Quét toàn bộ NetworkInterface đang hoạt động
            if (string.IsNullOrEmpty(detectedIp))
            {
                try
                {
                    NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                    foreach (NetworkInterface ni in interfaces)
                    {
                        if (ni.OperationalStatus != OperationalStatus.Up) continue;
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                        string name = ni.Name.ToLower();

                        // Bỏ qua card ảo (VMware, VirtualBox, Hyper-V, WSL, vEthernet, Hamachi)
                        if (name.Contains("vethernet") || name.Contains("vmware") || name.Contains("virtual") ||
                            name.Contains("hyper-v") || name.Contains("wsl") || name.Contains("hamachi"))
                        {
                            continue;
                        }

                        IPInterfaceProperties properties = ni.GetIPProperties();
                        foreach (UnicastIPAddressInformation uni in properties.UnicastAddresses)
                        {
                            if (uni.Address.AddressFamily == AddressFamily.InterNetwork)
                            {
                                string ip = uni.Address.ToString();
                                if (IsValidIPv4(ip))
                                {
                                    // Ưu tiên cao hơn nếu là Wireless / Wi-Fi
                                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || name.Contains("wlan") || name.Contains("wi-fi"))
                                    {
                                        detectedIp = ip;
                                        break;
                                    }

                                    if (detectedIp == null)
                                    {
                                        detectedIp = ip;
                                    }
                                }
                            }
                        }

                        if (!string.IsNullOrEmpty(detectedIp) && ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                        {
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WifiNetworkHelper] Lỗi khi quét NetworkInterface: {ex.Message}");
                }
            }

            // Cách 3: Fallback qua Dns.GetHostEntry
            if (string.IsNullOrEmpty(detectedIp))
            {
                try
                {
                    IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());
                    foreach (IPAddress ip in host.AddressList)
                    {
                        if (ip.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string str = ip.ToString();
                            if (IsValidIPv4(str))
                            {
                                detectedIp = str;
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            cachedLocalIp = !string.IsNullOrEmpty(detectedIp) ? detectedIp : "127.0.0.1";
            lastIpCheckTime = Time.realtimeSinceStartup;
            return cachedLocalIp;
        }

        private static bool IsValidIPv4(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return false;
            if (ip == "127.0.0.1" || ip == "0.0.0.0") return false;
            if (ip.StartsWith("169.254.")) return false; // APIPA link-local
            return true;
        }
    }
}
