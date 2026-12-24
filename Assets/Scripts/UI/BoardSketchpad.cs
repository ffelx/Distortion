using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Distortion.Quest.QuestSkin;

namespace Distortion.Quest
{
    public sealed class BoardSketchpad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler, IEndDragHandler
    {
        private ChalkDrawing drawing;
        private Texture2D texture;
        private Color32[] render;
        private RectTransform area, cue;
        private Button pen, eraser, undo, redo;
        private bool erasing, active;
        private int pointer;
        private PointerEventData.InputButton button;
        private static readonly Color32 Highlight = new Color32(205, 172, 115, 52);

        public static void Mount(RectTransform board, QuestSkin skin, ChalkDrawing model)
        {
            var area = Rect(board, "Scratch area", 649, 104, 530, 420);
            var image = AttachGraphic<RawImage>(area);
            var pad = area.gameObject.AddComponent<BoardSketchpad>();
            pad.drawing = model;
            pad.area = area;
            pad.render = new Color32[ChalkDrawing.Width * ChalkDrawing.Height];
            pad.texture = new Texture2D(ChalkDrawing.Width, ChalkDrawing.Height, TextureFormat.RGBA32, false)
            {
                name = "Board chalk", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            image.texture = pad.texture;
            image.raycastTarget = true;
            pad.cue = skin.Label(area, "Пиши здесь", 0, 157, 530, 100, 38,
                new Color32(224, 220, 195, 87), alignment: TextAnchor.MiddleCenter, customFont: skin.Handwriting).rectTransform;
            Button Tool(string text, float x, float width, System.Action action) =>
                skin.Button(board, text, x, 530, width, 47, () => { if (!pad.active) action(); },
                    QuestButtonStyle.Quiet, fontSize: 19);
            pad.pen = Tool("Мел", 649, 75, () => pad.Select(false));
            pad.eraser = Tool("Ластик", 727, 91, () => pad.Select(true));
            pad.undo = Tool("Отменить", 833, 112, model.Undo);
            pad.redo = Tool("Вернуть", 946, 101, model.Redo);
            Tool("Очистить", 1067, 112, model.Clear);
            pad.Select(false);
            pad.Refresh(true);
        }

        private void Select(bool useEraser)
        {
            erasing = useEraser;
            pen.GetComponent<Image>().color = erasing ? TransparentHit : Highlight;
            eraser.GetComponent<Image>().color = erasing ? Highlight : TransparentHit;
        }

        private void Refresh(bool full = false)
        {
            if (!full && !drawing.HasChanges) return;
            drawing.UpdateRange(out int first, out int last, full);
            for (int i = first; i <= last; i++)
                render[i] = new Color32(234, 240, 235, drawing[i]);
            texture.SetPixels32(render);
            texture.Apply(false, false);
            cue.gameObject.SetActive(drawing.Blank);
            undo.interactable = drawing.CanUndo;
            redo.interactable = drawing.CanRedo;
        }

        private void LateUpdate()
        {
            var kb = Keyboard.current;
            if (!active && kb != null && kb.ctrlKey.isPressed)
            {
                if (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.shiftKey.isPressed)) drawing.Redo();
                else if (kb.zKey.wasPressedThisFrame) drawing.Undo();
            }
            Refresh();
        }

        private void Point(PointerEventData e, bool begin)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var local)
                || !area.rect.Contains(local)) { drawing.BreakLine(); return; }
            Vector2 uv = UnityEngine.Rect.PointToNormalized(area.rect, local);
            int x = Mathf.RoundToInt(uv.x * (ChalkDrawing.Width - 1));
            int y = Mathf.RoundToInt(uv.y * (ChalkDrawing.Height - 1));
            if (begin) drawing.Begin(x, y, erasing || button == PointerEventData.InputButton.Right);
            else drawing.Move(x, y);
        }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e)
        {
            if (active || e.button == PointerEventData.InputButton.Middle) return;
            pointer = e.pointerId;
            button = e.button;
            active = true;
            Point(e, true);
        }
        private bool Owns(PointerEventData e) => active && e.pointerId == pointer && e.button == button;
        public void OnDrag(PointerEventData e) { if (Owns(e)) Point(e, false); }
        public void OnPointerUp(PointerEventData e)
        {
            if (!Owns(e)) return;
            Point(e, false);
            active = false;
        }
        public void OnEndDrag(PointerEventData e) { if (Owns(e)) active = false; }
        private void OnApplicationFocus(bool focused) { if (!focused) active = false; }
        private void OnDisable() => active = false;
        private void OnDestroy() { if (texture != null) Destroy(texture); }
    }
}
