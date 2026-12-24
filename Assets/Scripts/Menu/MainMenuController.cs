using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Distortion.Quest;

namespace Distortion
{
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string RoomScene = "Room";
        private const string VolumeKey = "Distortion.MasterVolume";

        private static readonly Color Paper = new Color32(242, 227, 200, 255);
        private static readonly Color Amber = new Color32(237, 182, 99, 255);
        private static readonly Color ButtonSurface = new Color32(73, 53, 38, 255);
        private static readonly Color HitArea = Color.clear;

        [SerializeField] private Texture2D background;
        [SerializeField, HideInInspector] private AudioClip clickClip;
        [SerializeField, HideInInspector] private EventSystem eventSystem;
        [SerializeField, HideInInspector] private CanvasGroup menuControls;
        [SerializeField, HideInInspector] private GameObject settings;
        [SerializeField, HideInInspector] private Slider volumeSlider;
        [SerializeField, HideInInspector] private Text volumeLabel;
        [SerializeField, HideInInspector] private Button settingsButton;

        private Font font;
        private QuestSkin menuSkin;
        private QuestAudioSettings audioSettings;
        private GameObject playOptions;
        private Text playStatus;
        private bool launching;

        private void Awake()
        {
            audioSettings = QuestAudioSettings.LoadDefault();
            if (audioSettings == null && clickClip == null) clickClip = UiAudioSettings.DefaultClick();
            AudioClip menuClick = MenuClick;
            if (menuClick == null)
                Debug.LogWarning("Не назначен звук кнопок: проверьте AudioSettings.asset.", this);
            else if (menuClick.loadState == AudioDataLoadState.Unloaded)
                menuClick.LoadAudioData();
            menuSkin = new QuestSkin(PlayClick);
            font = menuSkin.Sans;
            if (eventSystem == null)
            {
                if (background == null)
                {
                    Debug.LogError("Assign a background texture to Main Menu Controller.", this);
                    enabled = false;
                    return;
                }

                BuildInterface();
            }

            if (!eventSystem.TryGetComponent<InputSystemUIInputModule>(out _))
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();

            int volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 100), 0, 100);
            AudioListener.volume = volume / 100f;
            settings.SetActive(false);
            menuControls.interactable = true;
            volumeSlider.SetValueWithoutNotify(volume);
            volumeLabel.text = $"{volume}%";
            if (volumeSlider.TryGetComponent<Image>(out var sliderHit)) SetInvisibleHitArea(sliderHit);
            ApplySettingsSkin();
            ApplyArtworkFeedback();
        }

        private AudioClip MenuClick => audioSettings != null ? audioSettings.click : clickClip;
        private void PlayClick() => QuestAudio.PlayClick(MenuClick,
            audioSettings != null ? audioSettings.GetVolume(QuestAudioChannel.Click) : .65f);

        private void ApplyArtworkFeedback()
        {
            var artwork = (RectTransform)menuControls.transform;
            var artworkTexture = artwork.GetComponent<RawImage>()?.texture as Texture2D ?? background;
            if (artworkTexture == null) return;
            Vector2 artworkSize = artwork.rect.size;
            foreach (var button in artwork.GetComponentsInChildren<Button>(true))
            {
                if (button.TryGetComponent<Image>(out var hit)) SetInvisibleHitArea(hit);
                Vector2[] outline = button.name switch
                {
                    "Играть" => new[] { new Vector2(193, 503), new Vector2(218, 486), new Vector2(388, 473),
                        new Vector2(417, 615), new Vector2(217, 658), new Vector2(202, 643) },
                    "Настройки" => new[] { new Vector2(516, 500), new Vector2(738, 478), new Vector2(793, 561),
                        new Vector2(804, 610), new Vector2(773, 642), new Vector2(517, 635) },
                    "Выход" => new[] { new Vector2(859, 489), new Vector2(916, 491), new Vector2(1111, 508),
                        new Vector2(1102, 638), new Vector2(841, 628), new Vector2(838, 610) },
                    _ => null
                };
                if (outline == null) continue;
                var previous = button.transform.Find("Highlight");
                if (previous != null) previous.gameObject.SetActive(false);

                var buttonRect = (RectTransform)button.transform;
                var size = buttonRect.rect.size;
                var bounds = new Rect(buttonRect.anchoredPosition.x, -buttonRect.anchoredPosition.y, size.x, size.y);
                var layer = QuestSkin.Rect(buttonRect, "Artwork feedback", 0, 0, size.x, size.y);
                Center(layer, size);
                var visual = QuestSkin.AttachGraphic<MenuArtworkFeedback>(layer);
                visual.Configure(artworkTexture, bounds, artworkSize, outline);
                visual.canvasRenderer.SetColor(new Color(1, 1, 1, 0));
                button.targetGraphic = visual;
                button.transition = Selectable.Transition.ColorTint;
                var colors = button.colors;
                colors.normalColor = new Color(1, 1, 1, 0);
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(.82f, .82f, .82f, 1);
                colors.selectedColor = new Color(1, 1, 1, .42f);
                colors.disabledColor = new Color(1, 1, 1, 0);
                colors.fadeDuration = .12f;
                button.colors = colors;
            }
        }

        private void ApplySettingsSkin()
        {
            if (settings.TryGetComponent<Image>(out var overlay))
                overlay.color = new Color(0, 0, 0, .76f);
            foreach (var image in settings.GetComponentsInChildren<Image>(true))
            {
                switch (image.gameObject.name)
                {
                    case "Panel": image.color = QuestSkin.Surface; break;
                    case "Accent": image.gameObject.SetActive(false); break;
                    case "Track": image.color = new Color32(61, 57, 51, 255); break;
                    case "Fill": image.color = QuestSkin.Primary; break;
                    case "Handle": image.color = QuestSkin.Foreground; break;
                }
            }
            foreach (var label in settings.GetComponentsInChildren<Text>(true))
            {
                label.font = label.text == "Настройки" ? menuSkin.Serif : menuSkin.Sans;
                label.color = QuestSkin.Foreground;
            }
            foreach (var button in settings.GetComponentsInChildren<Button>(true))
            {
                if (button.targetGraphic != null) button.targetGraphic.color = QuestSkin.Primary;
                var label = button.GetComponentInChildren<Text>(true);
                if (label != null) label.color = QuestSkin.Ink;
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = QuestSkin.Focus;
                colors.pressedColor = new Color(.72f, .70f, .66f);
                button.colors = colors;
            }
        }

        private void OnDestroy() => menuSkin?.Dispose();

        private GameObject BuildInterface()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            eventSystem = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (canvasObject.scene != gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(eventSystem.gameObject, gameObject.scene);
                SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
            }
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var canvas = (RectTransform)canvasObject.transform;
            var referenceSize = new Vector2(1280, 731);
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = referenceSize;

            RectTransform artwork = AddRect(canvas, "Artwork", new Rect());
            Center(artwork, referenceSize);
            var image = QuestSkin.AttachGraphic<RawImage>(artwork);
            image.texture = background;
            image.raycastTarget = false;

            BuildMenu(artwork);
            BuildSettings(canvas);

            return canvasObject;
        }

#if UNITY_EDITOR
        public bool HasEditableInterface => eventSystem != null;
        public bool HasBackground => background != null;

        public GameObject CreateEditableInterface()
        {
            if (Application.isPlaying || HasEditableInterface || !HasBackground || !gameObject.scene.IsValid())
                return null;

            const string operation = "Create Distortion UI";
            UnityEditor.Undo.IncrementCurrentGroup();
            int group = UnityEditor.Undo.GetCurrentGroup();
            UnityEditor.Undo.SetCurrentGroupName(operation);
            UnityEditor.Undo.RegisterCompleteObjectUndo(this, operation);
            GameObject canvas = BuildInterface();
            UnityEditor.Undo.RegisterCreatedObjectUndo(canvas, operation);
            UnityEditor.Undo.RegisterCreatedObjectUndo(eventSystem.gameObject, operation);
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            UnityEditor.Undo.CollapseUndoOperations(group);
            return canvas;
        }
#endif

        private void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true)
                return;

            if (playOptions != null)
            {
                PlayClick();
                ClosePlayOptions();
            }
            else if (settings.activeSelf)
                CloseSettings();
        }

        private void BuildMenu(RectTransform artwork)
        {
            menuControls = artwork.gameObject.AddComponent<CanvasGroup>();

            Button play = AddArtworkButton(artwork, "Играть", new Rect(200, 477, 214, 172), Play);
            settingsButton = AddArtworkButton(artwork, "Настройки", new Rect(520, 481, 263, 158), OpenSettings);
            AddArtworkButton(artwork, "Выход", new Rect(844, 490, 263, 141), Quit);

            eventSystem.firstSelectedGameObject = play.gameObject;
        }

        private void BuildSettings(RectTransform canvas)
        {
            Image dim = AddImage(canvas, "Settings", new Rect(), new Color32(12, 10, 9, 218), true);
            Stretch(dim.rectTransform);
            settings = dim.gameObject;

            Image panel = AddImage(dim.rectTransform, "Panel", new Rect(), new Color32(37, 29, 24, 255));
            Center(panel.rectTransform, new Vector2(448, 256));
            RectTransform content = panel.rectTransform;
            AddImage(content, "Accent", new Rect(0, 0, 448, 3), Amber);
            AddLabel(content, "Настройки", new Rect(28, 22, 392, 48), 36, TextAnchor.MiddleLeft);
            AddLabel(content, "Громкость", new Rect(29, 86, 235, 33), 24, TextAnchor.MiddleLeft);
            volumeLabel = AddLabel(content, "100%", new Rect(309, 86, 110, 33), 24,
                TextAnchor.MiddleRight);
            volumeSlider = AddVolumeSlider(content, new Rect(28, 123, 392, 40));
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.Events.UnityEventTools.AddPersistentListener<float>(volumeSlider.onValueChanged, SetVolume);
            else
#endif
                volumeSlider.onValueChanged.AddListener(SetVolume);
            AddTextButton(content, "Назад", new Rect(283, 183, 137, 46), CloseSettings);
            settings.SetActive(false);
        }

        public void SetVolume(float value)
        {
            int percent = Mathf.RoundToInt(value);
            AudioListener.volume = percent / 100f;
            volumeLabel.text = $"{percent}%";
            PlayerPrefs.SetInt(VolumeKey, percent);
        }

        public void OpenSettings()
        {
            if (launching || settings.activeSelf) return;
            PlayClick();
            menuControls.interactable = false;
            settings.SetActive(true);
            eventSystem.SetSelectedGameObject(volumeSlider.gameObject);
        }

        public void CloseSettings()
        {
            if (!settings.activeSelf) return;
            PlayClick();
            PlayerPrefs.Save();
            settings.SetActive(false);
            menuControls.interactable = true;
            eventSystem.SetSelectedGameObject(settingsButton.gameObject);
        }

        public void Play()
        {
            if (playOptions != null || launching) return;
            PlayClick();
            if (new SaveRepository().Load() == null)
            {
                StartQuest(LaunchMode.NewGame);
                return;
            }
            ShowPlayOptions("Найдено сохранение.\nНовая игра начнётся со вступления.", true);
        }

        private void ShowPlayOptions(string message, bool canContinue)
        {
            menuControls.interactable = false;
            RectTransform canvas = (RectTransform)menuControls.transform.parent;
            Image dim = AddImage(canvas, "Play options", new Rect(), new Color(0, 0, 0, .78f), true);
            Stretch(dim.rectTransform);
            playOptions = dim.gameObject;
            Image panel = AddImage(dim.rectTransform, "Play panel", new Rect(), QuestSkin.Surface);
            Center(panel.rectTransform, new Vector2(510, 362));
            RectTransform content = panel.rectTransform;
            menuSkin.Label(content, "Продолжить игру?", 32, 22, 446, 54, 34, QuestSkin.Foreground,
                customFont: menuSkin.Serif);
            playStatus = menuSkin.Label(content, message, 32, 88, 446, 68, 21, QuestSkin.Muted,
                alignment: TextAnchor.UpperLeft);
            Button next = menuSkin.Button(content, "Продолжить", 32, 166, 446, 52, () => StartQuest(LaunchMode.Continue),
                canContinue ? QuestButtonStyle.Primary : QuestButtonStyle.Quiet);
            next.interactable = canContinue;
            Button restart = menuSkin.Button(content, "Новая игра", 32, 229, 446, 52, () => StartQuest(LaunchMode.NewGame),
                canContinue ? QuestButtonStyle.Quiet : QuestButtonStyle.Primary);
            menuSkin.Button(content, "Назад", 328, 298, 150, 44, ClosePlayOptions, QuestButtonStyle.Quiet,
                QuestGlyphKind.Back, fontSize: 20);
            eventSystem.SetSelectedGameObject((canContinue ? next : restart).gameObject);
        }

        private void ClosePlayOptions()
        {
            if (playOptions == null) return;
            playOptions.SetActive(false);
            Destroy(playOptions);
            playOptions = null;
            playStatus = null;
            menuControls.interactable = true;
            eventSystem.SetSelectedGameObject(eventSystem.firstSelectedGameObject);
        }

        private void StartQuest(LaunchMode mode)
        {
            if (launching) return;
            if (mode == LaunchMode.NewGame && !new SaveRepository().ResetForNewGame(out _))
            {
                const string message = "Не удалось сбросить прогресс.\nПопробуйте ещё раз.";
                if (playStatus != null) playStatus.text = message;
                else ShowPlayOptions(message, false);
                return;
            }
            launching = true;
            QuestLaunch.Mode = mode;
            SceneManager.LoadScene(RoomScene);
        }

        public void Quit()
        {
            if (launching) return;
            PlayClick();
            launching = true;
            menuControls.interactable = false;
            StartCoroutine(QuitAfterClick());
        }

        private IEnumerator QuitAfterClick()
        {
            AudioClip clip = MenuClick;
            yield return new WaitForSecondsRealtime(clip != null ? Mathf.Min(clip.length + .03f, .25f) : .03f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static Button AddArtworkButton(RectTransform parent, string name, Rect bounds, UnityAction action)
        {
            Image hit = AddImage(parent, name, bounds, HitArea, true);
            Button button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            BindButton(button, action);
            return button;
        }

        private Button AddTextButton(RectTransform parent, string caption, Rect bounds, UnityAction action)
        {
            Image face = AddImage(parent, caption, bounds, ButtonSurface, true);
            Button button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            BindButton(button, action);
            AddLabel(face.rectTransform, caption, new Rect(0, 0, bounds.width, bounds.height), 23,
                TextAnchor.MiddleCenter);
            return button;
        }

        private static void BindButton(Button button, UnityAction action)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick, action);
                return;
            }
#endif
            button.onClick.AddListener(action);
        }

        private static Slider AddVolumeSlider(RectTransform parent, Rect bounds)
        {
            Image hit = AddImage(parent, "Volume slider", bounds, HitArea, true);
            RectTransform track = AddImage(hit.rectTransform, "Track",
                new Rect(10, 16, bounds.width - 20, 8), ButtonSurface).rectTransform;
            Image fill = AddImage(track, "Fill", new Rect(), Amber);
            Stretch(fill.rectTransform);

            RectTransform handleArea = AddRect(hit.rectTransform, "Handle area",
                new Rect(10, 0, bounds.width - 20, bounds.height));
            Image handle = AddImage(handleArea, "Handle", new Rect(), Paper);
            Center(handle.rectTransform, new Vector2(18, 26));

            Slider slider = hit.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(100f);
            return slider;
        }

        private Text AddLabel(RectTransform parent, string caption, Rect bounds, int size, TextAnchor alignment)
        {
            var label = QuestSkin.AttachGraphic<Text>(AddRect(parent, caption, bounds));
            label.font = font;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = Paper;
            label.text = caption;
            label.raycastTarget = false;
            return label;
        }

        private static Image AddImage(RectTransform parent, string name, Rect bounds, Color color,
            bool raycastTarget = false)
        {
            var image = QuestSkin.AttachGraphic<Image>(AddRect(parent, name, bounds));
            image.color = color;
            image.raycastTarget = raycastTarget;
            if (raycastTarget && color.a == 0) SetInvisibleHitArea(image);
            return image;
        }

        private static void SetInvisibleHitArea(Image image)
        {
            image.color = Color.clear;
            image.raycastTarget = true;
            image.alphaHitTestMinimumThreshold = 0;
            image.canvasRenderer.cullTransparentMesh = false;
        }

        private static RectTransform AddRect(RectTransform parent, string name, Rect bounds)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            rect.sizeDelta = bounds.size;
            return rect;
        }

        private static void Center(RectTransform rect, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
