using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Distortion.Quest
{
    public sealed class QuestGame : MonoBehaviour
    {
        [SerializeField] private QuestDefinition chapter;
        [SerializeField] private Camera roomCamera;
        [SerializeField] private Light2D lightPrefab;
        [SerializeField, Min(1)] private float introCharactersPerSecond = 34;
        [SerializeField, Min(.2f)] private float introAutoAdvance = 3.4f;
        [SerializeField, Min(.1f)] private float zoomDuration = .58f;
        [SerializeField, Min(2.5f)] private float awakeningDurationSeconds = AwakeningSequence.DefaultDuration;

        private QuestSession session;
        private SaveRepository saves;
        private RoomView room;
        private QuestUI ui;
        private CameraMotion motion;
        private QuestAudio audio;
        private QuestCursor cursor;
        private HotspotPlacement hovered;
        private string selectedItem;
        private bool introActive, transition, saveOk = true, exiting;
        private bool introInputArmed;
        private float introInputReadyAt;
        private int introLine;
        private float introVisible, introHold;
        private float nextHint, lastShake = -10;
        private Vector2 previousPointer;

        private void Start()
        {
            roomCamera = roomCamera != null ? roomCamera : Camera.main;
            if (chapter == null || chapter.startView == null || roomCamera == null)
            {
                Debug.LogError("QuestGame requires a Chapter asset, start view and a Camera.", this);
                enabled = false;
                return;
            }

            AudioListener.volume = Mathf.Clamp(PlayerPrefs.GetInt("Distortion.MasterVolume", 100), 0, 100) / 100f;
            saves = new SaveRepository();
            LaunchMode mode = QuestLaunch.TakeMode();
            session = new QuestSession(chapter, mode == LaunchMode.NewGame ? null : saves.Load(chapter.chapterId));
            room = new RoomView(transform, chapter.spriteLitMaterial, lightPrefab);
            motion = new CameraMotion(roomCamera, chapter);
            cursor = new QuestCursor();
            audio = new QuestAudio(gameObject, chapter);
            ui = new QuestUI(chapter, ToggleInventory, TogglePerception, Back, ClearSelection, Pause,
                Resume, ApplySelected, ExitToMenu, RequestSkipIntro, Navigate, ChooseItem, () => audio.Click());
            session.Changed += OnSessionChanged;
            room.Show(session.CurrentView, session);
            motion.Reset();
            ui.Refresh(session, null);
            audio.SetPerception(session.State.perception);
            Save();
            previousPointer = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            Activity();

            if (!session.State.introSeen)
            {
                ui.SetHud(false);
                if (chapter.introLines != null && chapter.introLines.Length > 0)
                {
                    introActive = true;
                    introInputReadyAt = Time.unscaledTime + .35f;
                    ui.ShowIntro(chapter.introLines[0]?.Trim(), 0);
                }
                else
                {
                    Debug.LogWarning("В главе нет текста вступления: " + chapter.chapterId, chapter);
                    StartCoroutine(Awaken());
                }
            }
            else
            {
                audio.Start();
                ui.SetHud(true);
            }
        }

        private void Update()
        {
            if (session == null) return;
            float dt = Time.unscaledDeltaTime;
            motion.Tick(dt);
            room.Tick(dt);
            ui.Tick(dt);

            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            bool click = mouse?.leftButton.wasPressedThisFrame == true;
            bool escape = keyboard?.escapeKey.wasPressedThisFrame == true;
            if (introActive)
            {
                if (!introInputArmed)
                {
                    if (Time.unscaledTime >= introInputReadyAt
                        && mouse?.leftButton.isPressed != true
                        && keyboard?.escapeKey.isPressed != true)
                        introInputArmed = true;
                    UpdateIntro(dt, false);
                    return;
                }
                if (escape)
                {
                    audio.Click();
                    SkipIntro();
                }
                else UpdateIntro(dt, click);
                return;
            }
            if (transition || exiting) return;

            if (keyboard?.iKey.wasPressedThisFrame == true)
            {
                if (ui.Modal == ModalKind.None || ui.Modal == ModalKind.Inventory)
                {
                    audio.Click();
                    ToggleInventory();
                }
                return;
            }
            if (escape)
            {
                audio.Click();
                if (ui.HasModal) Resume();
                else if (!string.IsNullOrEmpty(selectedItem)) ClearSelection();
                else Pause();
                return;
            }
            if (mouse == null) return;
            Vector2 pointer = mouse.position.ReadValue();
            if ((pointer - previousPointer).sqrMagnitude > 36)
            {
                previousPointer = pointer;
                Activity();
            }
            if (click) Activity();

            if (ui.HasModal || ui.PointerOverUI(pointer) || !Application.isFocused)
                EndHover();
            else
            {
                Vector3 world = roomCamera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, 10));
                var placement = room.Hit(world, out bool important);
                Hover(placement, important, pointer);
                if (click && placement != null) ClickHotspot(placement, world);
            }

            if (!ui.HasModal && Time.unscaledTime >= nextHint)
            {
                var view = session.CurrentView;
                ui.Think(session.HasFlag(chapter.firstClueFlag) && !string.IsNullOrWhiteSpace(view.idleHintAfterClue)
                    ? view.idleHintAfterClue : view.idleHint, 7, true);
                nextHint = Time.unscaledTime + chapter.hintDelay;
            }
        }

        private void UpdateIntro(float dt, bool click)
        {
            string line = chapter.introLines[introLine]?.Trim() ?? "";
            if (introVisible < line.Length)
            {
                introVisible = click ? line.Length : Mathf.Min(line.Length, introVisible + dt * introCharactersPerSecond);
                ui.ShowIntro(line, Mathf.FloorToInt(introVisible));
                return;
            }
            introHold += dt;
            if (click || introHold >= introAutoAdvance)
            {
                introLine++;
                introVisible = introHold = 0;
                if (introLine >= chapter.introLines.Length) SkipIntro();
                else ui.ShowIntro(chapter.introLines[introLine]?.Trim(), 0);
            }
        }

        private void SkipIntro()
        {
            if (!introActive || transition) return;
            introActive = false;
            ui.EndIntro();
            StartCoroutine(Awaken());
        }

        private void RequestSkipIntro()
        {
            if (introInputArmed) SkipIntro();
        }

        private IEnumerator Awaken()
        {
            transition = true;
            ui.SetHud(false);
            ui.Fade(1);
            ui.OpenEyes(0);
            motion.Reset();
            audio.Start();
            yield return null;
            float duration = awakeningDurationSeconds >= 2.5f
                ? awakeningDurationSeconds : AwakeningSequence.DefaultDuration;
            float elapsed = 0;
            while (elapsed < duration)
            {
                AwakeningFrame frame = AwakeningSequence.Evaluate(elapsed / duration);
                ui.OpenEyes(frame.Opening);
                ui.Fade(frame.Darkness);
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .08f);
            }
            ui.OpenEyes(1);
            ui.Fade(0);
            session.FinishIntro();
            ui.SetHud(true);
            ui.Think(chapter.awakeningThought, 6.5f);
            transition = false;
            Activity(false);
        }

        private void Hover(HotspotPlacement placement, bool important, Vector2 pointer)
        {
            var state = placement == null ? null : session.Resolve(placement.hotspot);
            if (state == null || state.action == HotspotAction.Hidden)
            {
                EndHover();
                return;
            }
            if (hovered != placement && important && Time.unscaledTime - lastShake >= chapter.shakeDuration)
            {
                motion.Shake();
                lastShake = Time.unscaledTime;
            }
            hovered = placement;
            ui.ShowTip(state.title, state.hover, pointer);
            cursor.Show(state.action, !string.IsNullOrEmpty(selectedItem));
        }

        private void EndHover()
        {
            hovered = null;
            ui.HideTip();
            cursor.Show(null, false);
        }

        private void ClickHotspot(HotspotPlacement placement, Vector2 focus)
        {
            var result = session.Interact(placement.hotspot, selectedItem);
            if (result.Kind == InteractionKind.None) return;
            audio.Click(result.Kind == InteractionKind.Collected);
            EndHover();
            motion.StopShake();
            switch (result.Kind)
            {
                case InteractionKind.Navigate:
                    if (result.Destination != null) StartCoroutine(ChangeView(result.Destination, false, focus));
                    break;
                case InteractionKind.Collected:
                    ui.ShowInspection(result.Title, result.Message, result.Item, true);
                    break;
                case InteractionKind.Inspect:
                    ui.ShowInspection(result.Title, result.Message);
                    break;
                case InteractionKind.Applied:
                    ClearSelection();
                    ui.ShowInspection(result.Title, result.Message, result.Item);
                    break;
                case InteractionKind.Rejected:
                    ui.Think(result.Message, 4);
                    break;
            }
        }

        private void Navigate(ViewDefinition destination)
        {
            if (!CanUseHud() || destination == null || destination == session.CurrentView) return;
            bool previous = session.CanGoBack && session.State.backStack[session.State.backStack.Count - 1] == destination.id;
            StartCoroutine(ChangeView(destination, previous, Vector2.zero));
        }

        private void Back()
        {
            if (!CanUseHud() || !session.CanGoBack) return;
            StartCoroutine(ChangeView(null, true, Vector2.zero));
        }

        private IEnumerator ChangeView(ViewDefinition destination, bool back, Vector2 focus)
        {
            transition = true;
            EndHover();
            Activity();
            motion.StopShake();
            ui.HideThought(true);
            ui.SetHud(false);
            float elapsed = 0, first = zoomDuration * .65f;
            Vector2 boundedFocus = new Vector2(Mathf.Clamp(focus.x, -2.8f, 2.8f), Mathf.Clamp(focus.y, -1.5f, 1.5f));
            while (elapsed < first)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / first));
                motion.SetZoom(Mathf.Lerp(1, back ? 1.04f : 1.34f, t), boundedFocus * (t * .72f));
                ui.Fade(t);
                yield return null;
            }
            if (back) session.GoBack(); else session.Navigate(destination);
            room.Show(session.CurrentView, session);
            motion.Reset();
            elapsed = 0;
            float second = Mathf.Max(.12f, zoomDuration - first);
            while (elapsed < second)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / second));
                motion.SetZoom(Mathf.Lerp(back ? 1.12f : 1.03f, 1, t), Vector2.zero);
                ui.Fade(1 - t);
                yield return null;
            }
            motion.Reset();
            ui.Fade(0);
            ui.SetHud(true);
            ui.Refresh(session, selectedItem);
            transition = false;
            Activity();
        }

        private bool CanUseHud() => session != null && !introActive && !transition && !ui.HasModal && !exiting;
        private void ToggleInventory()
        {
            if (introActive || transition || exiting) return;
            if (ui.Modal == ModalKind.Inventory) Resume();
            else if (!ui.HasModal)
            {
                Activity();
                EndHover();
                ui.ShowInventory();
            }
        }

        private void ChooseItem(string itemId)
        {
            if (ui.Modal != ModalKind.Inventory || !session.HasItem(itemId)) return;
            Activity();
            if (itemId == selectedItem)
            {
                ClearSelection();
                return;
            }
            if (string.IsNullOrEmpty(selectedItem))
            {
                selectedItem = itemId;
                ui.Refresh(session, selectedItem, "");
                return;
            }
            var result = session.Combine(selectedItem, itemId);
            if (result.Kind == InteractionKind.Applied)
                selectedItem = result.Item != null && session.HasItem(result.Item.id) ? result.Item.id : null;
            ui.Refresh(session, selectedItem, result.Message ?? "");
        }

        private void ClearSelection()
        {
            selectedItem = null;
            ui.Refresh(session, selectedItem, "");
            Activity();
        }

        private void TogglePerception()
        {
            if (!CanUseHud()) return;
            EndHover();
            Activity();
            session.TogglePerception();
        }

        private void Pause()
        {
            if (!CanUseHud()) return;
            Activity();
            EndHover();
            Save();
            ui.ShowPause(saveOk);
        }

        private void Resume()
        {
            if (!ui.HasModal) return;
            bool inventory = ui.Modal == ModalKind.Inventory;
            if (inventory) selectedItem = null;
            ui.CloseModal();
            if (inventory) ui.Refresh(session, selectedItem, "");
            Activity();
        }

        private void ApplySelected()
        {
            if (ui.Modal != ModalKind.Inventory || !session.HasItem(selectedItem)) return;
            ui.CloseModal();
            ui.Refresh(session, selectedItem, "");
            Activity();
        }

        private void ExitToMenu()
        {
            if (exiting) return;
            exiting = true;
            Save();
            SceneManager.LoadScene("MainMenu");
        }

        private void Activity(bool hideThought = true)
        {
            nextHint = Time.unscaledTime + chapter.hintDelay;
            if (hideThought) ui?.HideThought();
        }

        private void OnSessionChanged()
        {
            if (!string.IsNullOrEmpty(selectedItem) && !session.HasItem(selectedItem)) selectedItem = null;
            room.Refresh(session);
            audio.SetPerception(session.State.perception);
            ui.Refresh(session, selectedItem);
            Save();
        }

        private void Save()
        {
            if (session != null) saveOk = saves.Save(session.State);
        }

        private void OnApplicationPause(bool paused) { if (paused) Save(); }
        private void OnApplicationQuit() => Save();
        private void OnDestroy()
        {
            if (session != null) session.Changed -= OnSessionChanged;
            cursor?.Dispose();
            audio?.Dispose();
            room?.Dispose();
            ui?.Dispose();
        }
    }
}
