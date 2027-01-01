using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>Opens with R while holding a chisel or bits. Picks which bits are cut or placed at once.</summary>
    public sealed class ChiselMenu : MonoBehaviour
    {
        const float RowStep = 56f;
        const float Top = 255f;
        const float ButtonSize = 76f;

        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        readonly Dictionary<ChiselMode, UnityEngine.UI.Text> buttons = new Dictionary<ChiselMode, UnityEngine.UI.Text>();
        GameObject panel;

        void Start()
        {
            Ui.AddCanvas(gameObject, order: 10);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();
            Build();
            panel.SetActive(false);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (panel.activeSelf)
            {
                if (keyboard.rKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) SetOpen(false);
            }
            else if (player.HasControl && keyboard.rKey.wasPressedThisFrame && (interactor.Chiselling || interactor.PlacingBits)) SetOpen(true);
        }

        void SetOpen(bool open)
        {
            panel.SetActive(open);
            player.SetMenuOpen(open);
            if (!open) return;
            foreach (KeyValuePair<ChiselMode, UnityEngine.UI.Text> button in buttons)
            {
                bool current = button.Key == interactor.Mode;
                button.Value.transform.parent.GetComponent<UnityEngine.UI.Image>().color = current ? Ui.Accent : Ui.Control;
                button.Value.color = current ? Ui.Dark : Ui.Light;
            }
        }

        void Pick(ChiselMode mode)
        {
            interactor.Mode = mode;
            SetOpen(false);
        }

        void Build()
        {
            UnityEngine.UI.Image back = Ui.AddImage("Panel", transform, Ui.Center, new Vector2(0f, 45f), new Vector2(1060f, 760f), Ui.SolidPanel);
            back.raycastTarget = true;
            panel = back.gameObject;
            Transform root = panel.transform;
            Ui.AddText("Title", root, Ui.Center, new Vector2(-240f, 330f), new Vector2(500f, 60f), 36, TextAnchor.MiddleLeft).text = "Bits to cut or place";
            Ui.AddText("Close", root, Ui.Center, new Vector2(240f, 330f), new Vector2(500f, 60f), 22, TextAnchor.MiddleRight).text = "R or Esc to close";

            var columns = new int[Enum.GetValues(typeof(ChiselShape)).Length];
            foreach (ChiselMode mode in ChiselMode.All)
            {
                int row = (int)mode.Shape, column = columns[row]++;
                float y = Top - row * RowStep;
                if (column == 0)
                {
                    string shape = ChiselMode.NameOf(mode.Shape);
                    Ui.AddText(shape, root, Ui.Center, new Vector2(-375f, y), new Vector2(230f, 50f), 24, TextAnchor.MiddleLeft).text = shape;
                    Ui.AddText($"{shape} Help", root, Ui.Center, new Vector2(-65f, y), new Vector2(390f, 50f), 20, TextAnchor.MiddleLeft).text = Describe(mode.Shape);
                }
                float width = mode.Size > 0 ? ButtonSize : 2f * ButtonSize + 8f;
                var position = new Vector2(150f + width / 2f + column * (ButtonSize + 8f), y);
                UnityEngine.UI.Text label = Ui.AddTextButton(mode.Name, root, position, new Vector2(width, 48f), Ui.Control, () => Pick(mode));
                label.text = mode.Size > 0 ? mode.Size.ToString() : "Use";
                buttons.Add(mode, label);
            }
        }

        static string Describe(ChiselShape shape)
        {
            switch (shape)
            {
                case ChiselShape.Cube: return "Around the crosshair";
                case ChiselShape.AlignedCube: return "On a fixed grid. 16 is a whole block";
                case ChiselShape.Line: return "Straight on to the block's edge";
                case ChiselShape.Plane: return "A full layer of the block";
                case ChiselShape.ConnectedPlane: return "The part of a layer that is joined up";
                case ChiselShape.Extrude: return "Push in or build out a surface";
                case ChiselShape.Sphere: return "A round hole or a dome";
                case ChiselShape.DrawnBox: return "Drag from corner to corner";
                case ChiselShape.DrawnLine: return "Drag from end to end";
                case ChiselShape.DrawnWall: return "Drag along a surface and away from it";
                default: return "Swap one material in the block";
            }
        }
    }
}
