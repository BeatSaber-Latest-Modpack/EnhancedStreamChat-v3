using BeatSaberMarkupLanguage;
using EnhancedStreamChat.Configuration;
using EnhancedStreamChat.Graphics;
using EnhancedStreamChat.Utilities;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Zenject;

namespace EnhancedStreamChat.Chat
{
    public class ESCFontManager : IInitializable
    {
        private static readonly string FontPath = Path.Combine(Environment.CurrentDirectory, "UserData", "ESC");
        private static readonly string FontAssetPath = Path.Combine(Environment.CurrentDirectory, "UserData", "FontAssets");
        private static readonly string MainFontPath = Path.Combine(FontAssetPath, "Main");
        private static readonly string FallBackFontPath = Path.Combine(FontAssetPath, "FallBack");
        private PluginConfig _pluginConfig;

        [Inject]
        public void Constact(PluginConfig pluginConfig)
        {
            this._pluginConfig = pluginConfig;
        }

        public bool IsInitialized { get; private set; } = false;

        private TMP_FontAsset _mainFont = null;

        public TMP_FontAsset MainFont
        {
            get
            {
                if (!this._mainFont) {
                    return null;
                }
                SetNoGlowShader(this._mainFont);
                return this._mainFont;
            }
            private set => this._mainFont = value;
        }

        private List<TMP_FontAsset> _fallbackFonts = new List<TMP_FontAsset>();
        public List<TMP_FontAsset> FallBackFonts
        {
            get
            {
                foreach (var font in this._fallbackFonts) {
                    SetNoGlowShader(font);
                }
                return this._fallbackFonts;
            }
            private set => this._fallbackFonts = value;
        }
        public EnhancedFontInfo FontInfo { get; private set; } = null;
        public void Initialize()
        {
            _ = SharedCoroutineStarter.Instance.StartCoroutine(this.CreateChatFont());
        }
        public IEnumerator CreateChatFont()
        {
            this.IsInitialized = false;
            yield return WaitUntilWithWarning(() => BeatSaberUtils.TMPNoGlowFontShader != null, "the TMP no-glow shader (BeatSaberUI.MainTextFont is still null)");
            if (this.MainFont != null) {
                GameObject.Destroy(this.MainFont);
            }
            foreach (var font in this.FallBackFonts) {
                if (font != null) {
                    GameObject.Destroy(font);
                }
            }

            if (!Directory.Exists(FontPath)) {
                _ = Directory.CreateDirectory(FontPath);
            }
            if (!Directory.Exists(MainFontPath)) {
                _ = Directory.CreateDirectory(MainFontPath);
            }
            if (!Directory.Exists(FallBackFontPath)) {
                _ = Directory.CreateDirectory(FallBackFontPath);
            }

            var fontName = this._pluginConfig.SystemFontName;
            TMP_FontAsset? asset = null;
            AssetBundle? bundle = null;
            foreach (var filename in Directory.EnumerateFiles(MainFontPath, "*.assets", SearchOption.TopDirectoryOnly)) {
                using (var fs = File.OpenRead(filename)) {
                    bundle = AssetBundle.LoadFromStream(fs);
                }
                if (bundle == null) {
                    Logger.Error($"Font setup: font bundle '{Path.GetFileName(filename)}' could not be loaded");
                }
                if (bundle != null) {
                    break;
                }
            }
            if (bundle != null) {
                foreach (var bundleItem in bundle.GetAllAssetNames()) {
                    asset = PrepareBundledFont(bundle.LoadAsset<TMP_FontAsset>(Path.GetFileNameWithoutExtension(bundleItem)));
                    if (asset != null) {
                        this.MainFont = asset;
                        break;
                    }
                }
                bundle.Unload(false);
            }
            if (this.MainFont == null) {
                foreach (var fontFile in Directory.EnumerateFiles(FontPath, "*", SearchOption.TopDirectoryOnly)) {
                    try {
                        var font = new Font(fontFile);
                        font.RequestCharactersInTexture(JPAll.JPText);
                        font.name = Path.GetFileNameWithoutExtension(fontFile);
                        if (font.name.ToLower() == fontName.ToLower()) {
                            asset = TMP_FontAsset.CreateFontAsset(font, 90, 6, GlyphRenderMode.SDFAA, 8192, 8192);
                            asset.ReadFontAssetDefinition();
                            this.MainFont = asset;
                            break;
                        }
                    }
                    catch (Exception e) {
                        Logger.Error(e);
                    }
                }
            }
            if (this.MainFont == null) {
                yield return WaitUntilWithWarning(() => FontManager.IsInitialized, "BSML FontManager to initialize");
                if (FontManager.TryGetTMPFontByFamily(fontName, out asset)) {
                    asset.ReadFontAssetDefinition();
                    asset.material.shader = BeatSaberUtils.TMPNoGlowFontShader;
                    this.MainFont = asset;
                }
                else {
                    Logger.Error($"Could not find font {fontName}! Falling back to Segoe UI");
                    fontName = "Segoe UI";
                    if (FontManager.TryGetTMPFontByFamily(fontName, out asset)) {
                        asset.ReadFontAssetDefinition();
                        this.MainFont = asset;
                    }
                    else {
                        Logger.Error("Could not find Segoe UI either, using the game's UI font");
                        this.MainFont = BeatSaberUI.MainTextFont;
                    }
                }
            }
            this._fallbackFonts.Clear();
            foreach (var fallbackFontPath in Directory.EnumerateFiles(FallBackFontPath, "*.assets")) {
                using (var fs = File.OpenRead(fallbackFontPath)) {
                    bundle = AssetBundle.LoadFromStream(fs);
                }
                if (bundle == null) {
                    continue;
                }
                foreach (var bundleItem in bundle.GetAllAssetNames()) {
                    asset = PrepareBundledFont(bundle.LoadAsset<TMP_FontAsset>(Path.GetFileNameWithoutExtension(bundleItem)));
                    if (asset != null) {
                        this._fallbackFonts.Add(asset);
                    }
                }
                bundle.Unload(false);
            }
            foreach (var osFontPath in Font.GetPathsToOSFonts()) {
                if (Path.GetFileNameWithoutExtension(osFontPath).ToLower() != "meiryo") {
                    continue;
                }
                try {
                    var meiryo = new Font(osFontPath)
                    {
                        name = Path.GetFileNameWithoutExtension(osFontPath)
                    };
                    asset = TMP_FontAsset.CreateFontAsset(meiryo);
                    if (asset != null) {
                        this._fallbackFonts.Add(asset);
                    }
                }
                catch (Exception e) {
                    Logger.Error(e);
                }
            }
            if (this.MainFont != null) {
                this.FontInfo = new EnhancedFontInfo(this.MainFont);
            }
            Logger.Info($"Chat font: '{(this.MainFont != null ? this.MainFont.name : "<none>")}' with {this._fallbackFonts.Count} fallback font(s)");
            this.IsInitialized = true;
        }

        private static void SetNoGlowShader(TMP_FontAsset font)
        {
            var shader = BeatSaberUtils.TMPNoGlowFontShader;
            if (font == null || font.material == null || shader == null) {
                return;
            }
            if (font.material.shader != shader) {
                font.material.shader = shader;
            }
        }

        /// <summary>
        /// Font assets in the bundles were built with an older TextMeshPro. Since Unity 6 (Beat Saber 1.46) their
        /// material reference does not deserialize anymore, so rebuild it from the atlas texture. Returns null when the
        /// asset is unusable, so the caller falls back to another font instead of failing the whole font setup.
        /// </summary>
        private static TMP_FontAsset PrepareBundledFont(TMP_FontAsset font)
        {
            if (font == null) {
                return null;
            }
            try {
                if (font.material == null) {
                    var atlas = font.atlasTexture;
                    if (atlas == null) {
                        Logger.Error($"Font setup: bundled font '{font.name}' has neither a material nor an atlas texture, ignoring it");
                        return null;
                    }
                    var material = new Material(BeatSaberUtils.TMPNoGlowFontShader);
                    material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
                    material.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
                    material.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
                    material.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
                    font.material = material;
                }
                font.ReadFontAssetDefinition();
                var characterCount = font.characterLookupTable?.Count ?? 0;
                if (characterCount == 0) {
                    Logger.Error($"Font setup: bundled font '{font.name}' has no characters, ignoring it");
                    return null;
                }
                return font;
            }
            catch (Exception e) {
                Logger.Error($"Font setup: bundled font '{font.name}' could not be used, ignoring it");
                Logger.Error(e);
                return null;
            }
        }

        private static IEnumerator WaitUntilWithWarning(Func<bool> condition, string waitingFor)
        {
            var startTime = Time.realtimeSinceStartup;
            var warned = false;
            while (!condition()) {
                if (!warned && Time.realtimeSinceStartup - startTime > 15f) {
                    Logger.Error($"Font setup: still waiting for {waitingFor} after 15s; chat will not appear until this completes");
                    warned = true;
                }
                yield return null;
            }
        }
    }
}
