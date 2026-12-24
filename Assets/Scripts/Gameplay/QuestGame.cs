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
        private string heldItem;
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
                Resume, ApplyItem, ExitToMenu, RequestSkipIntro, Navigate, CompareItems, () => audio.Click());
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
            audio.Tick();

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

            if (ui.Modal == ModalKind.Reading && keyboard?.spaceKey.wasPressedThisFrame == true && !escape)
            {
                ui.RevealReading();
                return;
            }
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
                if (ui.CancelInventoryDrag()) return;
                if (ui.HasModal) Resume();
                else if (!string.IsNullOrEmpty(heldItem)) ClearSelection();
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
                if (view.id == "room.nightstand_view" && session.HasFlag("drawer.open"))
                {
                    if (session.HasFlag("drawer.diary.taken"))
                        ui.Think(session.CanChooseSecretEnding ? "В ящике больше ничего нет." : "Можно прочитать дневник в инвентаре.", 7, true);
                    else ui.Think("Надо осмотреть содержимое ящика.", 7, true);
                }
                else ui.Think(session.HasFlag(chapter.firstClueFlag) && !string.IsNullOrWhiteSpace(view.idleHintAfterClue)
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
            bool hangerReady = placement.hotspot.id == "wardrobe.hanger" && heldItem == "item.sweater";
            ui.ShowTip(state.title, hangerReady ? "Повесить свитер" : state.hover, pointer);
            cursor.Show(state.action, !string.IsNullOrEmpty(heldItem));
        }

        private void EndHover()
        {
            hovered = null;
            ui.HideTip();
            cursor.Show(null, false);
        }

        private void ClickHotspot(HotspotPlacement placement, Vector2 focus)
        {
            var result = session.Interact(placement.hotspot, heldItem);
            if (result.Kind == InteractionKind.None) return;
            var source = session.CurrentView.detailView != null ? session.CurrentView.detailView : session.CurrentView;
            if (result.Kind == InteractionKind.Applied && placement.hotspot.id == "drawer.lock" && source.openingClip != null)
                audio.PlayObject(source.openingClip);
            else audio.Click(result.Kind == InteractionKind.Collected || (result.Kind == InteractionKind.Read && result.Item != null));
            EndHover();
            motion.StopShake();
            switch (result.Kind)
            {
                case InteractionKind.Board:
                    ui.ShowBoard();
                    break;
                case InteractionKind.Read:
                    if (result.Item != null) ui.ShowJournal(new ReadingSession(session, result.Reading), result.Item);
                    else ui.ShowReading(result.Reading, () => audio.Click(true));
                    break;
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
                    if (result.Item != null || !string.IsNullOrWhiteSpace(result.Message))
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
            ui.Refresh(session, heldItem);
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

        private InteractionResult CompareItems(string first, string second)
        {
            if (ui.Modal != ModalKind.Inventory) return default;
            Activity();
            return session.Combine(first, second);
        }

        private void ClearSelection()
        {
            heldItem = null;
            ui.Refresh(session, heldItem);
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
            if (ui.Modal == ModalKind.BoardZoom)
            {
                Save();
                ui.ShowBoard();
                return;
            }
            ui.CloseModal();
            ui.Refresh(session, heldItem);
            Activity();
        }

        private void ApplyItem(string itemId)
        {
            if (ui.Modal != ModalKind.Inventory || !session.HasItem(itemId)) return;
            var item = chapter.FindItem(itemId);
            if (item != null && item.document != null)
            {
                ui.CloseModal();
                ui.ShowJournal(session.OpenInventoryDocument(itemId), item);
                Activity();
                return;
            }
            if (heldItem == itemId)
            {
                heldItem = null;
                ui.Refresh(session, heldItem);
                Activity();
                return;
            }
            heldItem = itemId;
            ui.CloseModal();
            ui.Refresh(session, heldItem);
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
            if (!string.IsNullOrEmpty(heldItem) && !session.HasItem(heldItem)) heldItem = null;
            room.Refresh(session);
            audio.SetPerception(session.State.perception);
            ui.Refresh(session, heldItem);
            Save();
        }

        private void Save()
        {
            if (session == null) return;
            session.PrepareSave();
            saveOk = saves.Save(session.State);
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
