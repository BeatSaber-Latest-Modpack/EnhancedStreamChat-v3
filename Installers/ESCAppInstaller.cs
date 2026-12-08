using BeatSaberMarkupLanguage.Animations;
using EnhancedStreamChat.CatCoreWrapper;
using EnhancedStreamChat.Chat;
using EnhancedStreamChat.Graphics;
using HMUI;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace EnhancedStreamChat.Installers
{
    internal class ESCAppInstaller : Zenject.Installer
    {
        public ESCAppInstaller()
        {
            // These are prefab templates used for the whole session (pools expand from them and CreateText
            // instantiates from one at runtime). They are created in whatever scene is active during app init,
            // which is unloaded since 1.46, so keep them alive explicitly.
            Object.DontDestroyOnLoad(this._image);
            Object.DontDestroyOnLoad(this._enhancedTextMeshProUGUI);
            Object.DontDestroyOnLoad(this._enhancedTextMeshProUGUIWithBackground);
        }

        public override void InstallBindings()
        {
            _ = this.Container.BindInterfacesAndSelfTo<CatCoreManager>().AsCached().NonLazy();
            // BindMemoryPool always registers IDisposable as an extra (non-singleton) contract. Since 1.46 the game binds
            // IDisposable with AsSingle in this same app container (PlatformInstaller), and Zenject asserts on the mix,
            // which breaks game init. Build the pools in a sub-container so only the pool types are exposed here.
            _ = this.Container.Bind(typeof(EnhancedImageInfo.Pool), typeof(EnhancedImage.Pool), typeof(EnhancedTextMeshProUGUIWithBackground.Pool))
                .FromSubContainerResolve()
                .ByMethod(this.InstallPools)
                .AsSingle();
            _ = this.Container.BindFactory<EnhancedTextMeshProUGUI, EnhancedTextMeshProUGUI.Factory>().FromMethod(this.CreateText);
            _ = this.Container.BindInterfacesAndSelfTo<ChatMessageBuilder>().AsCached().NonLazy();
            _ = this.Container.BindInterfacesAndSelfTo<SharedChatResolver>().AsSingle().NonLazy();
            _ = this.Container.BindInterfacesAndSelfTo<ESCFontManager>().AsSingle().NonLazy();
            _ = this.Container.BindInterfacesAndSelfTo<ChatImageProvider>().AsSingle();
        }

        private void InstallPools(DiContainer container)
        {
            _ = container.BindMemoryPool<EnhancedImageInfo, EnhancedImageInfo.Pool>().WithInitialSize(20);
            _ = container.BindMemoryPool<EnhancedImage, EnhancedImage.Pool>().WithInitialSize(50).FromComponentInNewPrefab(this._image);
            _ = container.BindMemoryPool<EnhancedTextMeshProUGUIWithBackground, EnhancedTextMeshProUGUIWithBackground.Pool>().WithInitialSize(64).FromComponentInNewPrefab(this._enhancedTextMeshProUGUIWithBackground);
        }

        private EnhancedTextMeshProUGUI CreateText(DiContainer container)
        {
            var copy = Object.Instantiate(this._enhancedTextMeshProUGUI);
            var result = copy.GetComponent<EnhancedTextMeshProUGUI>();
            result.Constract(container.Resolve<EnhancedImage.Pool>(), container.Resolve<ESCFontManager>());
            copy.SetActive(true);
            return result;
        }

        /// <summary>
        /// The text template is kept inactive so TextMeshPro's Awake never runs on it: this installer is constructed before
        /// any default font is registered, and an active template logged "The LiberationSans SDF Font Asset was not found".
        /// Copies are activated in <see cref="CreateText"/>.
        /// </summary>
        private static GameObject CreateInactiveTextTemplate()
        {
            var template = new GameObject(nameof(EnhancedTextMeshProUGUI));
            template.SetActive(false);
            _ = template.AddComponent<RectTransform>();
            _ = template.AddComponent<EnhancedTextMeshProUGUI>();
            return template;
        }

        private readonly GameObject _image = new GameObject(nameof(EnhancedImage), typeof(RectTransform), typeof(AnimationStateUpdater), typeof(EnhancedImage));
        private readonly GameObject _enhancedTextMeshProUGUI = CreateInactiveTextTemplate();
        private readonly GameObject _enhancedTextMeshProUGUIWithBackground = new GameObject(nameof(EnhancedTextMeshProUGUIWithBackground), typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter), typeof(ImageView), typeof(EnhancedTextMeshProUGUIWithBackground));
    }
}
