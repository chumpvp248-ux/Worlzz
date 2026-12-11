using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Worlzz.UI
{
    /// <summary>
    /// Hệ thống Thiết kế Giao diện Hiện đại (Neo-Arcade Glass & Carbon UI Theme):
    /// - Cung cấp Bảng màu, Sprite Bo góc 9-Slice độ nét cao (Glass Card, Neon Rim, Pill, Circle, Icons)
    ///   dùng chung cho cả uGUI Canvas (MainMenu, Garage, Settings, Lobby, PostRace) lẫn Editor Setup.
    /// - Cung cấp hàm dựng Component hiện đại: Thẻ kính bo góc, Nút bấm có dải màu nhấn + Animation Hover,
    ///   Thanh Progress Bar phân khúc, Pill Toggle Switch, Slider có Handle phát sáng, TMP_Dropdown hoàn chỉnh.
    /// - Cung cấp hàm vẽ Bo góc & Glow phần cứng cho IMGUI (HUD trong trận & Minimap Frame).
    /// </summary>
    public static class ModernUITheme
    {
        #region Theme Palette (Neo-Arcade Carbon & Neon)
        public static readonly Color BackdropScrim = new Color(0.015f, 0.025f, 0.06f, 0.90f);
        public static readonly Color GlassPanelBg = new Color(0.055f, 0.082f, 0.145f, 0.96f);
        public static readonly Color GlassCardBg = new Color(0.082f, 0.118f, 0.205f, 0.94f);
        public static readonly Color GlassElevatedBg = new Color(0.115f, 0.165f, 0.275f, 0.96f);
        public static readonly Color GlassRowBg = new Color(0.070f, 0.102f, 0.180f, 0.92f);
        public static readonly Color GlassInputBg = new Color(0.045f, 0.068f, 0.125f, 0.98f);

        public static readonly Color BorderSubtle = new Color(0.32f, 0.55f, 0.85f, 0.34f);
        public static readonly Color TopSheenColor = new Color(1f, 1f, 1f, 0.10f);

        public static readonly Color AccentCyan = new Color(0.12f, 0.86f, 1.00f, 1f);
        public static readonly Color AccentGold = new Color(1.00f, 0.80f, 0.18f, 1f);
        public static readonly Color AccentEmerald = new Color(0.16f, 0.86f, 0.48f, 1f);
        public static readonly Color AccentOrange = new Color(1.00f, 0.52f, 0.14f, 1f);
        public static readonly Color AccentCoral = new Color(0.96f, 0.28f, 0.34f, 1f);
        public static readonly Color AccentPurple = new Color(0.68f, 0.36f, 0.96f, 1f);

        public static readonly Color TextPrimary = new Color(0.95f, 0.97f, 1.00f, 1f);
        public static readonly Color TextSecondary = new Color(0.66f, 0.78f, 0.92f, 0.92f);
        public static readonly Color TextMuted = new Color(0.48f, 0.58f, 0.72f, 0.85f);
        #endregion

        #region Cached Procedural / Resource Sprites
        private static Sprite s_GlassCard;
        private static Sprite s_GlassBorder;
        private static Sprite s_Pill;
        private static Sprite s_PillBorder;
        private static Sprite s_Circle;
        private static Sprite s_SoftGlow;
        private static Sprite s_TopHighlight;
        private static Sprite s_Checkmark;
        private static Sprite s_CloseX;
        private static Sprite s_ChevronDown;
        private static Sprite s_GridTile;

        private static readonly List<UnityEngine.Object> runtimeCachedObjects = new List<UnityEngine.Object>();

        public static Sprite GlassCardSprite => GetOrLoadSprite(ref s_GlassCard, "UI/UI_GlassCard", () => BuildRoundedSprite(64, 14f, 16, true, false));
        public static Sprite GlassBorderSprite => GetOrLoadSprite(ref s_GlassBorder, "UI/UI_GlassBorder", () => BuildRoundedBorderSprite(64, 14f, 2.2f, 16));
        public static Sprite PillSprite => GetOrLoadSprite(ref s_Pill, "UI/UI_Pill", () => BuildRoundedSprite(64, 28f, 30, true, false));
        public static Sprite PillBorderSprite => GetOrLoadSprite(ref s_PillBorder, "UI/UI_PillBorder", () => BuildRoundedBorderSprite(64, 28f, 2.0f, 30));
        public static Sprite CircleSprite => GetOrLoadSprite(ref s_Circle, "UI/UI_Circle", () => BuildCircleSprite(64));
        public static Sprite SoftGlowSprite => GetOrLoadSprite(ref s_SoftGlow, "UI/UI_SoftGlow", () => BuildSoftGlowSprite(128));
        public static Sprite TopHighlightSprite => GetOrLoadSprite(ref s_TopHighlight, "UI/UI_TopHighlight", () => BuildTopHighlightSprite(64, 14f, 16));
        public static Sprite CheckmarkSprite => GetOrLoadSprite(ref s_Checkmark, "UI/UI_Checkmark", () => BuildCheckmarkSprite(48));
        public static Sprite CloseXSprite => GetOrLoadSprite(ref s_CloseX, "UI/UI_CloseX", () => BuildCloseXSprite(48));
        public static Sprite ChevronDownSprite => GetOrLoadSprite(ref s_ChevronDown, "UI/UI_ChevronDown", () => BuildChevronDownSprite(48));
        public static Sprite GridTileSprite => GetOrLoadSprite(ref s_GridTile, "UI/UI_GridTile", () => BuildGridTileSprite(64));

        private static Sprite GetOrLoadSprite(ref Sprite cache, string resourcePath, Func<Sprite> fallbackBuilder)
        {
            if (cache != null) return cache;
            cache = Resources.Load<Sprite>(resourcePath);
            if (cache != null) return cache;
            cache = fallbackBuilder();
            return cache;
        }

        private static Sprite WrapTextureAsSprite(Texture2D tex, Vector4 border)
        {
            tex.hideFlags = HideFlags.DontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border);
            sp.hideFlags = HideFlags.DontSave;
            runtimeCachedObjects.Add(tex);
            runtimeCachedObjects.Add(sp);
            return sp;
        }

        private static float RoundedBoxSDF(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize + new Vector2(radius, radius);
            return Mathf.Min(Mathf.Max(d.x, d.y), 0f) + Vector2.Max(d, Vector2.zero).magnitude - radius;
        }

        public static Texture2D GenerateRoundedTexture(int size, float radius, bool verticalSheen, bool clampRepeat = false)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            Vector2 halfSize = new Vector2(size * 0.5f - 1f, size * 0.5f - 1f);

            for (int y = 0; y < size; y++)
            {
                float tY = (float)y / Mathf.Max(1, size - 1);
                float shade = verticalSheen ? Mathf.Lerp(0.90f, 1.0f, tY) : 1.0f;

                for (int x = 0; x < size; x++)
                {
                    float dist = RoundedBoxSDF(new Vector2(x, y) - center, halfSize, radius);
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }
            if (clampRepeat) tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateRoundedBorderTexture(int size, float radius, float thickness)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            Vector2 halfSize = new Vector2(size * 0.5f - 1f, size * 0.5f - 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = RoundedBoxSDF(new Vector2(x, y) - center, halfSize, radius);
                    float outerAlpha = Mathf.Clamp01(0.5f - dist);
                    float innerAlpha = Mathf.Clamp01(0.5f - (dist + thickness));
                    float rimAlpha = Mathf.Clamp01(outerAlpha - innerAlpha);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, rimAlpha));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f - 1.5f;
            Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) - r;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateSoftGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float maxR = size * 0.5f;
            Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float normD = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), c) / maxR);
                    float falloff = Mathf.Pow(1f - normD, 2.35f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, falloff));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateTopHighlightTexture(int size, float radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            Vector2 halfSize = new Vector2(size * 0.5f - 1f, size * 0.5f - 1f);

            for (int y = 0; y < size; y++)
            {
                float tY = (float)y / Mathf.Max(1, size - 1);
                float sheen = tY > 0.45f ? Mathf.Pow((tY - 0.45f) / 0.55f, 1.8f) * 0.85f : 0f;
                if (y >= size - 3) sheen = 1.0f;

                for (int x = 0; x < size; x++)
                {
                    float dist = RoundedBoxSDF(new Vector2(x, y) - center, halfSize, radius);
                    float shapeAlpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, shapeAlpha * sheen));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        private static float SegmentDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        public static Texture2D GenerateCheckmarkTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 a = new Vector2(size * 0.20f, size * 0.48f);
            Vector2 b = new Vector2(size * 0.42f, size * 0.25f);
            Vector2 c = new Vector2(size * 0.80f, size * 0.72f);
            float stroke = size * 0.085f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Mathf.Min(SegmentDist(p, a, b), SegmentDist(p, b, c)) - stroke;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateCloseXTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float pad = size * 0.26f;
            Vector2 a = new Vector2(pad, pad);
            Vector2 b = new Vector2(size - pad, size - pad);
            Vector2 c = new Vector2(pad, size - pad);
            Vector2 dPt = new Vector2(size - pad, pad);
            float stroke = size * 0.075f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Mathf.Min(SegmentDist(p, a, b), SegmentDist(p, c, dPt)) - stroke;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateChevronDownTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 a = new Vector2(size * 0.22f, size * 0.64f);
            Vector2 b = new Vector2(size * 0.50f, size * 0.34f);
            Vector2 c = new Vector2(size * 0.78f, size * 0.64f);
            float stroke = size * 0.075f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Mathf.Min(SegmentDist(p, a, b), SegmentDist(p, b, c)) - stroke;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D GenerateGridTileTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool line = (x == 0 || y == 0);
                    bool dot = (x < 3 && y < 3);
                    float a = dot ? 0.25f : (line ? 0.09f : 0f);
                    tex.SetPixel(x, y, new Color(0.25f, 0.72f, 1f, a));
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply(false, false);
            return tex;
        }

        private static Sprite BuildRoundedSprite(int size, float radius, int border, bool verticalSheen, bool clampRepeat)
            => WrapTextureAsSprite(GenerateRoundedTexture(size, radius, verticalSheen, clampRepeat), new Vector4(border, border, border, border));

        private static Sprite BuildRoundedBorderSprite(int size, float radius, float thickness, int border)
            => WrapTextureAsSprite(GenerateRoundedBorderTexture(size, radius, thickness), new Vector4(border, border, border, border));

        private static Sprite BuildCircleSprite(int size)
            => WrapTextureAsSprite(GenerateCircleTexture(size), Vector4.zero);

        private static Sprite BuildSoftGlowSprite(int size)
            => WrapTextureAsSprite(GenerateSoftGlowTexture(size), Vector4.zero);

        private static Sprite BuildTopHighlightSprite(int size, float radius, int border)
            => WrapTextureAsSprite(GenerateTopHighlightTexture(size, radius), new Vector4(border, border, border, border));

        private static Sprite BuildCheckmarkSprite(int size)
            => WrapTextureAsSprite(GenerateCheckmarkTexture(size), Vector4.zero);

        private static Sprite BuildCloseXSprite(int size)
            => WrapTextureAsSprite(GenerateCloseXTexture(size), Vector4.zero);

        private static Sprite BuildChevronDownSprite(int size)
            => WrapTextureAsSprite(GenerateChevronDownTexture(size), Vector4.zero);

        private static Sprite BuildGridTileSprite(int size)
        {
            Texture2D tex = GenerateGridTileTexture(size);
            tex.hideFlags = HideFlags.DontSave;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontSave;
            runtimeCachedObjects.Add(tex);
            runtimeCachedObjects.Add(sp);
            return sp;
        }
        #endregion

        #region uGUI Modern Builders & Styling
        public static TMP_FontAsset ResolveFont(Transform hintTransform = null)
        {
            if (hintTransform != null)
            {
                var tmp = hintTransform.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null && tmp.font != null) return tmp.font;
            }
            return TMP_Settings.defaultFontAsset;
        }

        public static GameObject CreateFullScreenScrim(Transform parent, string name = "ModalScrim", float alpha = 0.88f)
        {
            GameObject scrim = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            scrim.transform.SetParent(parent, false);
            RectTransform rt = scrim.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = scrim.GetComponent<Image>();
            img.color = new Color(BackdropScrim.r, BackdropScrim.g, BackdropScrim.b, alpha);
            img.raycastTarget = true;
            return scrim;
        }

        public static Image ApplyGlassCard(GameObject target, Color fillColor, Color borderColor, bool usePillShape = false, bool addTopSheen = true)
        {
            if (target == null) return null;
            Image bg = target.GetComponent<Image>() ?? target.AddComponent<Image>();
            bg.sprite = usePillShape ? PillSprite : GlassCardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = fillColor;

            // Border child
            Transform oldBorder = target.transform.Find("GlassBorder");
            Image borderImg;
            if (oldBorder != null)
            {
                borderImg = oldBorder.GetComponent<Image>();
            }
            else
            {
                GameObject borderObj = new GameObject("GlassBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                borderObj.transform.SetParent(target.transform, false);
                RectTransform brt = borderObj.GetComponent<RectTransform>();
                brt.anchorMin = Vector2.zero;
                brt.anchorMax = Vector2.one;
                brt.offsetMin = Vector2.zero;
                brt.offsetMax = Vector2.zero;
                borderImg = borderObj.GetComponent<Image>();
                borderImg.raycastTarget = false;
            }

            if (borderImg != null)
            {
                borderImg.sprite = usePillShape ? PillBorderSprite : GlassBorderSprite;
                borderImg.type = Image.Type.Sliced;
                borderImg.color = borderColor;
                borderImg.transform.SetAsLastSibling();
            }

            if (addTopSheen && !usePillShape && target.transform.Find("GlassTopSheen") == null)
            {
                GameObject sheenObj = new GameObject("GlassTopSheen", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                sheenObj.transform.SetParent(target.transform, false);
                RectTransform srt = sheenObj.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0f, 0.55f);
                srt.anchorMax = Vector2.one;
                srt.offsetMin = new Vector2(2f, 0f);
                srt.offsetMax = new Vector2(-2f, -1f);
                Image sheenImg = sheenObj.GetComponent<Image>();
                sheenImg.sprite = TopHighlightSprite;
                sheenImg.type = Image.Type.Sliced;
                sheenImg.color = TopSheenColor;
                sheenImg.raycastTarget = false;
                sheenObj.transform.SetAsFirstSibling();
            }

            return borderImg;
        }

        public static void SetGlassBorderColor(GameObject target, Color borderColor)
        {
            if (target == null) return;
            Transform border = target.transform.Find("GlassBorder");
            if (border != null && border.TryGetComponent<Image>(out var borderImg))
            {
                borderImg.color = borderColor;
            }
            if (target.TryGetComponent<ModernUIButtonFX>(out var fx))
            {
                fx.Configure(border != null ? border.GetComponent<Image>() : null, borderColor);
            }
        }

        public static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, Vector2 pos, Vector2 size,
            float fontSize, Color color, TMP_FontAsset font = null, TextAlignmentOptions align = TextAlignmentOptions.Center,
            FontStyles style = FontStyles.Bold)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset resolved = font != null ? font : ResolveFont(parent);
            if (resolved != null) tmp.font = resolved;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static GameObject CreateAccentDivider(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            GameObject div = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            div.transform.SetParent(parent, false);
            RectTransform rt = div.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = div.GetComponent<Image>();
            img.sprite = PillSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return div;
        }

        public static Button CreateModernButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
            Color accentColor, TMP_FontAsset font = null, float fontSize = 16f, bool solidAccentStyle = false,
            bool usePill = false, string subtitle = null, bool leftAccentBar = false)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Color fillColor = solidAccentStyle
                ? new Color(accentColor.r * 0.72f + 0.04f, accentColor.g * 0.72f + 0.05f, accentColor.b * 0.72f + 0.08f, 0.96f)
                : GlassCardBg;
            Color rimColor = solidAccentStyle
                ? new Color(Mathf.Clamp01(accentColor.r + 0.25f), Mathf.Clamp01(accentColor.g + 0.25f), Mathf.Clamp01(accentColor.b + 0.25f), 0.72f)
                : new Color(accentColor.r, accentColor.g, accentColor.b, 0.58f);

            Image borderImg = ApplyGlassCard(btnObj, fillColor, rimColor, usePill, !usePill);

            if (leftAccentBar && !usePill)
            {
                GameObject stripe = new GameObject("AccentStripe", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                stripe.transform.SetParent(btnObj.transform, false);
                RectTransform stRt = stripe.GetComponent<RectTransform>();
                stRt.anchorMin = new Vector2(0f, 0.16f);
                stRt.anchorMax = new Vector2(0f, 0.84f);
                stRt.pivot = new Vector2(0f, 0.5f);
                stRt.anchoredPosition = new Vector2(8f, 0f);
                stRt.sizeDelta = new Vector2(5f, 0f);
                Image stImg = stripe.GetComponent<Image>();
                stImg.sprite = PillSprite;
                stImg.type = Image.Type.Sliced;
                stImg.color = accentColor;
                stImg.raycastTarget = false;
            }

            Button btn = btnObj.GetComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.18f, 1.24f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.90f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.45f, 0.48f, 0.55f, 0.55f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            float leftPad = leftAccentBar ? 22f : 12f;
            TextAlignmentOptions align = leftAccentBar ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;

            if (string.IsNullOrEmpty(subtitle))
            {
                TextMeshProUGUI tmp = CreateTMP(btnObj.transform, "Text", label, Vector2.zero, Vector2.zero, fontSize, Color.white, font, align);
                RectTransform txtRt = tmp.rectTransform;
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(leftPad, 2f);
                txtRt.offsetMax = new Vector2(-12f, -2f);
            }
            else
            {
                TextMeshProUGUI tmp = CreateTMP(btnObj.transform, "Text", label, Vector2.zero, Vector2.zero, fontSize, Color.white, font,
                    leftAccentBar ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Bottom);
                RectTransform txtRt = tmp.rectTransform;
                txtRt.anchorMin = new Vector2(0f, 0.46f);
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(leftPad, 0f);
                txtRt.offsetMax = new Vector2(-12f, -4f);

                TextMeshProUGUI sub = CreateTMP(btnObj.transform, "Subtitle", subtitle, Vector2.zero, Vector2.zero, Mathf.Max(11f, fontSize - 4f), TextSecondary, font,
                    leftAccentBar ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Top, FontStyles.Normal);
                RectTransform subRt = sub.rectTransform;
                subRt.anchorMin = Vector2.zero;
                subRt.anchorMax = new Vector2(1f, 0.46f);
                subRt.offsetMin = new Vector2(leftPad, 4f);
                subRt.offsetMax = new Vector2(-12f, 0f);
            }

            ModernUIButtonFX fx = btnObj.AddComponent<ModernUIButtonFX>();
            fx.Configure(borderImg, accentColor);

            return btn;
        }

        public static Button CreateIconCloseButton(Transform parent, string name, Vector2 pos, float diameter = 38f)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(diameter, diameter);

            Image border = ApplyGlassCard(btnObj, new Color(0.14f, 0.08f, 0.11f, 0.92f), new Color(AccentCoral.r, AccentCoral.g, AccentCoral.b, 0.65f), true, false);

            GameObject iconObj = new GameObject("CloseIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(btnObj.transform, false);
            RectTransform irt = iconObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.24f, 0.24f);
            irt.anchorMax = new Vector2(0.76f, 0.76f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            Image icon = iconObj.GetComponent<Image>();
            icon.sprite = CloseXSprite;
            icon.color = new Color(1f, 0.62f, 0.66f, 1f);
            icon.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            var cb = btn.colors;
            cb.highlightedColor = new Color(1.25f, 1.05f, 1.05f, 1f);
            cb.pressedColor = new Color(0.8f, 0.75f, 0.75f, 1f);
            btn.colors = cb;

            ModernUIButtonFX fx = btnObj.AddComponent<ModernUIButtonFX>();
            fx.Configure(border, AccentCoral, 1.08f);
            return btn;
        }

        public static GameObject CreatePillBadge(Transform parent, string name, string text, Vector2 pos, Vector2 size,
            Color tintColor, Color textColor, TMP_FontAsset font, out TextMeshProUGUI valueText, float fontSize = 15f)
        {
            GameObject pill = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pill.transform.SetParent(parent, false);
            RectTransform rt = pill.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            ApplyGlassCard(pill, new Color(tintColor.r * 0.22f + 0.04f, tintColor.g * 0.22f + 0.06f, tintColor.b * 0.22f + 0.10f, 0.94f),
                new Color(tintColor.r, tintColor.g, tintColor.b, 0.65f), true, false);

            valueText = CreateTMP(pill.transform, "ValueText", text, Vector2.zero, new Vector2(size.x - 16f, size.y - 4f), fontSize, textColor, font);
            return pill;
        }

        public static Slider CreateModernSlider(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor, bool withHandle = true)
        {
            GameObject sliderObj = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderObj.transform.SetParent(parent, false);
            RectTransform rt = sliderObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Slider slider = sliderObj.GetComponent<Slider>();

            // Pill Track Background
            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.22f);
            bgRt.anchorMax = new Vector2(1f, 0.78f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.sprite = PillSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.08f, 0.12f, 0.20f, 0.96f);

            // Fill Area
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.22f);
            faRt.anchorMax = new Vector2(1f, 0.78f);
            faRt.offsetMin = new Vector2(2f, 2f);
            faRt.offsetMax = new Vector2(-2f, -2f);

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.GetComponent<Image>();
            fillImg.sprite = PillSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = fillColor;

            slider.fillRect = fillRt;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            if (withHandle)
            {
                GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
                handleArea.transform.SetParent(sliderObj.transform, false);
                RectTransform haRt = handleArea.GetComponent<RectTransform>();
                haRt.anchorMin = Vector2.zero;
                haRt.anchorMax = Vector2.one;
                haRt.offsetMin = new Vector2(10f, 0f);
                haRt.offsetMax = new Vector2(-10f, 0f);

                GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                handleObj.transform.SetParent(handleArea.transform, false);
                RectTransform hRt = handleObj.GetComponent<RectTransform>();
                float knobSize = Mathf.Max(22f, size.y + 4f);
                hRt.sizeDelta = new Vector2(knobSize, knobSize);

                Image hImg = handleObj.GetComponent<Image>();
                hImg.sprite = CircleSprite;
                hImg.color = Color.white;

                GameObject innerDot = new GameObject("KnobAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                innerDot.transform.SetParent(handleObj.transform, false);
                RectTransform idRt = innerDot.GetComponent<RectTransform>();
                idRt.anchorMin = new Vector2(0.28f, 0.28f);
                idRt.anchorMax = new Vector2(0.72f, 0.72f);
                idRt.offsetMin = Vector2.zero;
                idRt.offsetMax = Vector2.zero;
                Image idImg = innerDot.GetComponent<Image>();
                idImg.sprite = CircleSprite;
                idImg.color = fillColor;
                idImg.raycastTarget = false;

                slider.handleRect = hRt;
                slider.targetGraphic = hImg;
            }
            else
            {
                slider.targetGraphic = fillImg;
            }

            return slider;
        }

        public static Toggle CreateModernCheckbox(Transform parent, string name, string labelText, Vector2 pos, Vector2 size, TMP_FontAsset font = null)
        {
            GameObject toggleObj = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            toggleObj.transform.SetParent(parent, false);
            RectTransform rt = toggleObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Toggle toggle = toggleObj.GetComponent<Toggle>();

            // Modern Rounded Checkbox Box
            GameObject boxObj = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            boxObj.transform.SetParent(toggleObj.transform, false);
            RectTransform boxRt = boxObj.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0f, 0.5f);
            boxRt.anchorMax = new Vector2(0f, 0.5f);
            boxRt.pivot = new Vector2(0f, 0.5f);
            boxRt.anchoredPosition = Vector2.zero;
            boxRt.sizeDelta = new Vector2(30f, 30f);

            Image boxImg = boxObj.GetComponent<Image>();
            ApplyGlassCard(boxObj, GlassInputBg, new Color(AccentCyan.r, AccentCyan.g, AccentCyan.b, 0.6f), false, false);

            // Crisp Checkmark Icon inside Box
            GameObject checkObj = new GameObject("Checkmark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            checkObj.transform.SetParent(boxObj.transform, false);
            RectTransform checkRt = checkObj.GetComponent<RectTransform>();
            checkRt.anchorMin = new Vector2(0.18f, 0.18f);
            checkRt.anchorMax = new Vector2(0.82f, 0.82f);
            checkRt.offsetMin = Vector2.zero;
            checkRt.offsetMax = Vector2.zero;
            Image checkImg = checkObj.GetComponent<Image>();
            checkImg.sprite = CheckmarkSprite;
            checkImg.color = AccentCyan;

            toggle.targetGraphic = boxImg;
            toggle.graphic = checkImg;
            toggle.isOn = true;

            TextMeshProUGUI label = CreateTMP(toggleObj.transform, "Label", labelText, Vector2.zero, new Vector2(size.x - 46f, 34f), 18f, TextPrimary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            RectTransform lblRt = label.rectTransform;
            lblRt.anchorMin = new Vector2(0f, 0.5f);
            lblRt.anchorMax = new Vector2(0f, 0.5f);
            lblRt.pivot = new Vector2(0f, 0.5f);
            lblRt.anchoredPosition = new Vector2(44f, 0f);

            return toggle;
        }

        public static TMP_Dropdown CreateModernDropdown(Transform parent, string name, Vector2 pos, Vector2 size, string defaultCaption = "1920 x 1080", TMP_FontAsset font = null)
        {
            TMP_FontAsset resolved = font != null ? font : ResolveFont(parent);

            GameObject dropObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_Dropdown));
            dropObj.transform.SetParent(parent, false);
            RectTransform rt = dropObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            ApplyGlassCard(dropObj, GlassInputBg, new Color(AccentCyan.r, AccentCyan.g, AccentCyan.b, 0.55f), false, false);
            TMP_Dropdown dd = dropObj.GetComponent<TMP_Dropdown>();

            // Caption Text Label
            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(dropObj.transform, false);
            RectTransform lblRt = labelObj.GetComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(16f, 2f);
            lblRt.offsetMax = new Vector2(-40f, -2f);
            TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
            if (resolved != null) label.font = resolved;
            label.text = defaultCaption;
            label.fontSize = 17f;
            label.fontStyle = FontStyles.Bold;
            label.color = TextPrimary;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            dd.captionText = label;

            // Arrow Chevron Down Icon
            GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            arrowObj.transform.SetParent(dropObj.transform, false);
            RectTransform art = arrowObj.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(1f, 0.5f);
            art.anchorMax = new Vector2(1f, 0.5f);
            art.pivot = new Vector2(1f, 0.5f);
            art.anchoredPosition = new Vector2(-12f, 0f);
            art.sizeDelta = new Vector2(18f, 18f);
            Image arrowImg = arrowObj.GetComponent<Image>();
            arrowImg.sprite = ChevronDownSprite;
            arrowImg.color = AccentCyan;
            arrowImg.raycastTarget = false;

            // Full Dropdown List Template (bắt buộc để bấm mở Dropdown chọn được thực tế)
            GameObject templateObj = new GameObject("Template", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
            templateObj.transform.SetParent(dropObj.transform, false);
            RectTransform trt = templateObj.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -4f);
            trt.sizeDelta = new Vector2(0f, 180f);
            ApplyGlassCard(templateObj, new Color(0.05f, 0.08f, 0.15f, 0.99f), new Color(AccentCyan.r, AccentCyan.g, AccentCyan.b, 0.72f), false, false);

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
            viewportObj.transform.SetParent(templateObj.transform, false);
            RectTransform vrt = viewportObj.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(4f, 4f);
            vrt.offsetMax = new Vector2(-4f, -4f);
            Image vImg = viewportObj.GetComponent<Image>();
            vImg.sprite = GlassCardSprite;
            vImg.type = Image.Type.Sliced;
            viewportObj.GetComponent<Mask>().showMaskGraphic = false;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform));
            contentObj.transform.SetParent(viewportObj.transform, false);
            RectTransform crt = contentObj.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.sizeDelta = new Vector2(0f, 36f);

            // Item Toggle
            GameObject itemObj = new GameObject("Item", typeof(RectTransform), typeof(Toggle));
            itemObj.transform.SetParent(contentObj.transform, false);
            RectTransform irt = itemObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(1f, 0.5f);
            irt.sizeDelta = new Vector2(0f, 34f);

            GameObject itemBg = new GameObject("Item Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            itemBg.transform.SetParent(itemObj.transform, false);
            RectTransform ibRt = itemBg.GetComponent<RectTransform>();
            ibRt.anchorMin = Vector2.zero;
            ibRt.anchorMax = Vector2.one;
            ibRt.offsetMin = new Vector2(2f, 1f);
            ibRt.offsetMax = new Vector2(-2f, -1f);
            Image ibImg = itemBg.GetComponent<Image>();
            ibImg.sprite = PillSprite;
            ibImg.type = Image.Type.Sliced;
            ibImg.color = new Color(0.10f, 0.16f, 0.28f, 0.85f);

            GameObject itemCheck = new GameObject("Item Checkmark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            itemCheck.transform.SetParent(itemObj.transform, false);
            RectTransform icRt = itemCheck.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(16f, 0f);
            icRt.sizeDelta = new Vector2(16f, 16f);
            Image icImg = itemCheck.GetComponent<Image>();
            icImg.sprite = CheckmarkSprite;
            icImg.color = AccentCyan;

            GameObject itemLblObj = new GameObject("Item Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            itemLblObj.transform.SetParent(itemObj.transform, false);
            RectTransform ilRt = itemLblObj.GetComponent<RectTransform>();
            ilRt.anchorMin = Vector2.zero;
            ilRt.anchorMax = Vector2.one;
            ilRt.offsetMin = new Vector2(32f, 2f);
            ilRt.offsetMax = new Vector2(-10f, -2f);
            TextMeshProUGUI itemTmp = itemLblObj.GetComponent<TextMeshProUGUI>();
            if (resolved != null) itemTmp.font = resolved;
            itemTmp.fontSize = 15f;
            itemTmp.color = TextPrimary;
            itemTmp.alignment = TextAlignmentOptions.MidlineLeft;

            Toggle itemToggle = itemObj.GetComponent<Toggle>();
            itemToggle.targetGraphic = ibImg;
            itemToggle.graphic = icImg;
            itemToggle.isOn = true;

            ScrollRect sr = templateObj.GetComponent<ScrollRect>();
            sr.content = crt;
            sr.viewport = vrt;
            sr.horizontal = false;
            sr.vertical = true;

            dd.template = trt;
            dd.itemText = itemTmp;
            dd.ClearOptions();
            dd.AddOptions(new List<string> { defaultCaption });
            dd.value = 0;
            dd.RefreshShownValue();

            templateObj.SetActive(false);
            return dd;
        }

        public static TMP_InputField CreateModernInputField(Transform parent, string name, string placeholderText, Vector2 pos, Vector2 size, TMP_FontAsset font = null)
        {
            TMP_FontAsset resolved = font != null ? font : ResolveFont(parent);

            GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_InputField));
            root.transform.SetParent(parent, false);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.sizeDelta = size;
            rootRt.anchoredPosition = pos;

            ApplyGlassCard(root, GlassInputBg, new Color(AccentCyan.r, AccentCyan.g, AccentCyan.b, 0.58f), false, false);

            TMP_InputField inputField = root.GetComponent<TMP_InputField>();

            GameObject textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(root.transform, false);
            RectTransform taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(18f, 6f);
            taRt.offsetMax = new Vector2(-18f, -6f);

            GameObject placeholder = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            placeholder.transform.SetParent(textArea.transform, false);
            RectTransform phRt = placeholder.GetComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = Vector2.zero;
            phRt.offsetMax = Vector2.zero;
            TextMeshProUGUI phText = placeholder.GetComponent<TextMeshProUGUI>();
            if (resolved != null) phText.font = resolved;
            phText.text = placeholderText;
            phText.fontSize = 17f;
            phText.color = new Color(0.55f, 0.68f, 0.84f, 0.55f);
            phText.alignment = TextAlignmentOptions.Center;

            GameObject text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            text.transform.SetParent(textArea.transform, false);
            RectTransform textRt = text.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            TextMeshProUGUI textComp = text.GetComponent<TextMeshProUGUI>();
            if (resolved != null) textComp.font = resolved;
            textComp.fontSize = 20f;
            textComp.fontStyle = FontStyles.Bold;
            textComp.color = AccentGold;
            textComp.alignment = TextAlignmentOptions.Center;

            inputField.textViewport = taRt;
            inputField.textComponent = textComp;
            inputField.placeholder = phText;

            return inputField;
        }
        #endregion

        #region IMGUI (OnGUI) Rounded Glass & Hardware Border Helpers
        public static void DrawGlassCardGUI(Rect rect, Color bgColor, Color borderColor, float radius = 12f, float borderWidth = 1.6f, Color? topAccent = null)
        {
            float safeRadius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.45f);
            // Soft outer drop shadow
            Rect shadowRect = new Rect(rect.x, rect.y + 3f, rect.width, rect.height);
            GUI.DrawTexture(shadowRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0f, 0f, 0f, 0.36f), 0f, safeRadius);

            // Glass Fill
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                bgColor, 0f, safeRadius);

            // Optional Top Specular / Neon Accent Bar
            if (topAccent.HasValue && rect.height > 18f)
            {
                Rect accentRect = new Rect(rect.x + 10f, rect.y + 2f, Mathf.Max(8f, rect.width - 20f), 2.5f);
                GUI.DrawTexture(accentRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    topAccent.Value, 0f, 1.5f);
            }

            // Crisp Anti-Aliased Neon / Glass Border
            if (borderWidth > 0.05f && borderColor.a > 0.01f)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    borderColor, borderWidth, safeRadius);
            }
        }

        public static void DrawRoundedRectGUI(Rect rect, Color color, float radius = 6f)
        {
            if (rect.width <= 0.5f || rect.height <= 0.5f) return;
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, r);
        }

        public static void DrawCircleGUI(Vector2 center, float diameter, Color fillColor, Color? rimColor = null, float rimWidth = 1.5f)
        {
            Rect r = new Rect(center.x - diameter * 0.5f, center.y - diameter * 0.5f, diameter, diameter);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fillColor, 0f, diameter * 0.5f);
            if (rimColor.HasValue && rimWidth > 0.1f)
            {
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, rimColor.Value, rimWidth, diameter * 0.5f);
            }
        }

        public static void DrawPillBadgeGUI(Rect rect, string text, GUIStyle style, Color bgColor, Color borderColor, Color textColor)
        {
            float r = Mathf.Min(rect.height * 0.5f, rect.width * 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, bgColor, 0f, r);
            if (borderColor.a > 0.02f)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, borderColor, 1.4f, r);
            }
            Color prev = GUI.color;
            GUI.color = Color.black;
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            GUI.color = textColor;
            GUI.Label(rect, text, style);
            GUI.color = prev;
        }
        #endregion
    }
}
