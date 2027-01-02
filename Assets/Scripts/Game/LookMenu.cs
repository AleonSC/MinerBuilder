using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>
    /// Opens with F. Picks how blocks look: one block, every block of a kind, the ones placed next,
    /// or everything at once. Also starts the editor for drawing new looks.
    /// </summary>
    public sealed class LookMenu : MonoBehaviour
    {
        const int Columns = 5;
        const int PageSize = Columns * 3;

        sealed class Cell
        {
            public UnityEngine.UI.Image Frame;
            public BlockIcon Icon;
            public UnityEngine.UI.Text Name;
        }

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;

        readonly List<UnityEngine.UI.Image> blockFrames = new List<UnityEngine.UI.Image>();
        readonly List<ushort> kinds = new List<ushort>();
        readonly List<BlockIcon> blockIcons = new List<BlockIcon>();
        readonly Cell[] cells = new Cell[PageSize];
        GameObject panel, picker;
        LookEditor editor;
        UnityEngine.UI.Text title, lookName, pageLabel, message, allLabel, lastLabel;
        UnityEngine.UI.Button thisButton, nextButton;
        BlockIcon preview;

        ushort block = Blocks.Grass;
        int selected;
        int page;
        bool hasTarget;
        VoxelHit target;

        BlockLooks Looks => worldView.Looks;
        BlockLook Selected => Looks.For(block)[selected];

        void Start()
        {
            Ui.AddCanvas(gameObject, order: 10);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();

            panel = Ui.AddImage("Panel", transform, Ui.Center, Vector2.zero, new Vector2(1200f, 800f), Ui.SolidPanel).gameObject;
            BuildPicker();
            editor = new LookEditor(panel.transform, cancel: () => ShowPicker("Nothing was saved."));
            panel.SetActive(false);
        }

        void OnDestroy()
        {
            editor?.Destroy();
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (panel.activeSelf)
            {
                if (keyboard.fKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
            }
            else if (player.HasControl && keyboard.fKey.wasPressedThisFrame) Open();
        }

        void Open()
        {
            hasTarget = interactor.TryGetTarget(out target);
            byte look = BlockLooks.Follow;
            if (hasTarget)
            {
                look = target.Look;
                block = target.Id;
            }
            else
            {
                ItemStack held = interactor.Inventory[interactor.SelectedSlot];
                if (!held.IsEmpty && (!Blocks.Get(held.Id).IsItem || Blocks.Get(held.Id).IsBits)) block = Blocks.Get(held.Id).Material;
            }

            player.SetMenuOpen(true);
            panel.SetActive(true);
            Select(block, look == BlockLooks.Follow ? Looks.GetCurrent(block) : look - 1);
            ShowPicker(hasTarget ? "" : "Aim at a block before pressing F to change just that one.");
        }

        void Close()
        {
            panel.SetActive(false);
            player.SetMenuOpen(false);
        }

        // Applying

        void ApplyToTarget()
        {
            worldView.World.SetLook(target.Block, block, BlockLooks.Fixed(selected));
            Say($"That block now looks {Selected.Name}.");
        }

        void ApplyToKind()
        {
            Looks.SetCurrent(block, selected);
            interactor.SetPlacingLook(block, BlockLooks.Follow);
            LookStore.SaveChoices(Looks);
            Say($"All {Blocks.Get(block).Name} blocks now look {Selected.Name}, except ones you set by hand.");
        }

        void ApplyToPlaced()
        {
            interactor.SetPlacingLook(block, BlockLooks.Fixed(selected));
            Say($"{Blocks.Get(block).Name} you place from now on will look {Selected.Name}.");
        }

        void ApplyStyleOrEdit()
        {
            if (Selected.Custom)
            {
                EditSelected();
                return;
            }
            Looks.SetStyle(selected);
            for (ushort id = 0; id < Blocks.Count; id++) interactor.SetPlacingLook(id, BlockLooks.Follow);
            LookStore.SaveChoices(Looks);
            Say($"Every kind of block now looks {Selected.Name}, except ones you set by hand.");
        }

        void Say(string text)
        {
            Refresh();
            message.text = text;
        }

        // Drawing

        void DrawNew()
        {
            string kind = Blocks.Get(block).Name;
            int number = 1;
            while (Looks.IndexOf(block, $"My {kind} {number}") >= 0) number++;
            string lookTitle = $"My {kind} {number}";

            OpenEditor(lookTitle, draft =>
            {
                int index = Looks.AddCustom(block, lookTitle);
                if (index < 0)
                {
                    ShowPicker("There is no room for more looks.");
                    return;
                }
                Store(index, draft);
            });
        }

        void EditSelected()
        {
            int index = selected;
            OpenEditor(Selected.Name, draft => Store(index, draft));
        }

        void OpenEditor(string heading, System.Action<LookDraft> onSave)
        {
            BlockLook look = Selected;
            BlockAtlas atlas = worldView.Atlas;
            var draft = new LookDraft(atlas.GetTile(look.Top), atlas.GetTile(look.Side), atlas.GetTile(look.Bottom));
            picker.SetActive(false);
            editor.Open(heading, draft, onSave);
        }

        void Store(int index, LookDraft draft)
        {
            BlockLook look = Looks.For(block)[index];
            worldView.Atlas.SetLook(look, draft.GetFace(0), draft.GetFace(1), draft.GetFace(2));
            worldView.Atlas.Apply();
            bool saved = LookStore.SaveLook(block, look.Name, draft);
            Select(block, index);
            ShowPicker(saved ? $"Saved {look.Name}. Now choose where to use it."
                : $"{look.Name} works until you quit, but it couldn't be saved to disk.");
        }

        // Picker page

        void BuildPicker()
        {
            picker = new GameObject("Picker", typeof(RectTransform));
            picker.transform.SetParent(panel.transform, false);
            Transform root = picker.transform;

            title = Ui.AddText("Title", root, Ui.Center, new Vector2(-290f, 360f), new Vector2(560f, 50f), 34, TextAnchor.MiddleLeft);
            Ui.AddText("Close Hint", root, Ui.Center, new Vector2(385f, 360f), new Vector2(380f, 50f), 22, TextAnchor.MiddleRight).text = "F or Esc to close";

            // Two rows of tabs, narrower the more blocks there are.
            for (ushort id = 1; id < Blocks.Count; id++)
                if (!Blocks.Get(id).IsItem && !Blocks.Get(id).IsLiquid) kinds.Add(id);
            int perRow = (kinds.Count + 1) / 2;
            float step = Mathf.Min(64f, 1146f / perRow), tabSize = step - 8f;
            for (int i = 0; i < kinds.Count; i++)
            {
                ushort kind = kinds[i];
                UnityEngine.UI.Button button = Ui.AddButton(Blocks.Get(kind).Name, root, new Vector2(-573f + tabSize / 2f + i % perRow * step, 301f - i / perRow * step),
                    Vector2.one * tabSize, Ui.Control, () => { Select(kind, Looks.GetCurrent(kind)); message.text = ""; });
                blockFrames.Add((UnityEngine.UI.Image)button.targetGraphic);
                blockIcons.Add(Ui.Add<BlockIcon>("Icon", button.transform, Ui.Center, Vector2.zero, Vector2.one * (tabSize * 0.75f)));
            }

            for (int i = 0; i < PageSize; i++)
            {
                int slot = i;
                var position = new Vector2(-503f + i % Columns * 150f, 135f - i / Columns * 150f);
                UnityEngine.UI.Button button = Ui.AddButton($"Look {i + 1}", root, position, Vector2.one * 140f, Ui.Control,
                    () => { Select(block, page * PageSize + slot); message.text = ""; });
                cells[i] = new Cell
                {
                    Frame = (UnityEngine.UI.Image)button.targetGraphic,
                    Icon = Ui.Add<BlockIcon>("Icon", button.transform, Ui.Center, new Vector2(0f, 14f), Vector2.one * 92f),
                    Name = Ui.AddText("Name", button.transform, Ui.Center, new Vector2(0f, -54f), new Vector2(134f, 28f), 18, TextAnchor.MiddleCenter),
                };
            }

            Ui.AddTextButton("<", root, new Vector2(-548f, -275f), new Vector2(50f, 44f), Ui.Control, () => TurnPage(-1));
            pageLabel = Ui.AddText("Page", root, Ui.Center, new Vector2(-460f, -275f), new Vector2(120f, 44f), 22, TextAnchor.MiddleCenter);
            Ui.AddTextButton(">", root, new Vector2(-372f, -275f), new Vector2(50f, 44f), Ui.Control, () => TurnPage(1));

            preview = Ui.Add<BlockIcon>("Preview", root, Ui.Center, new Vector2(400f, 100f), Vector2.one * 190f);
            lookName = Ui.AddText("Look Name", root, Ui.Center, new Vector2(400f, -20f), new Vector2(350f, 40f), 28, TextAnchor.MiddleCenter);

            var size = new Vector2(350f, 50f);
            Ui.AddText("Use Label", root, Ui.Center, new Vector2(400f, -62f), new Vector2(350f, 30f), 20, TextAnchor.MiddleLeft).text = "Use this look on";
            thisButton = Ui.AddTextButton("Just this block", root, new Vector2(400f, -105f), size, Ui.Control, ApplyToTarget)
                .GetComponentInParent<UnityEngine.UI.Button>();
            allLabel = Ui.AddTextButton("All of this kind", root, new Vector2(400f, -161f), size, Ui.Control, ApplyToKind);
            nextButton = Ui.AddTextButton("Ones I place next", root, new Vector2(400f, -217f), size, Ui.Control, ApplyToPlaced)
                .GetComponentInParent<UnityEngine.UI.Button>();
            lastLabel = Ui.AddTextButton("Every kind of block", root, new Vector2(400f, -273f), size, Ui.Control, ApplyStyleOrEdit);
            Ui.AddTextButton("Draw my own from this", root, new Vector2(400f, -350f), new Vector2(350f, 60f), Ui.Accent, DrawNew);

            message = Ui.AddText("Message", root, Ui.Center, new Vector2(-190f, -350f), new Vector2(770f, 60f), 22, TextAnchor.MiddleLeft);
        }

        void ShowPicker(string text)
        {
            editor.Close();
            picker.SetActive(true);
            Say(text);
        }

        void Select(ushort kind, int index)
        {
            block = kind;
            selected = index;
            page = index / PageSize;
            Refresh();
        }

        void TurnPage(int by)
        {
            page = Mathf.Clamp(page + by, 0, (Looks.For(block).Count - 1) / PageSize);
            Refresh();
        }

        void Refresh()
        {
            string kind = Blocks.Get(block).Name;
            IReadOnlyList<BlockLook> looks = Looks.For(block);
            title.text = $"How {kind} looks";
            lookName.text = Selected.Name;
            allLabel.text = $"All {kind}";
            lastLabel.text = Selected.Custom ? "Edit this look" : "Every kind of block";
            thisButton.interactable = hasTarget && target.Id == block;
            nextButton.interactable = !Blocks.Get(block).IsPlant;
            pageLabel.text = $"{page + 1} of {(looks.Count - 1) / PageSize + 1}";
            preview.Show(worldView.Atlas, block, Selected);

            for (int i = 0; i < blockIcons.Count; i++)
            {
                ushort id = kinds[i];
                blockFrames[i].color = id == block ? Ui.Accent : Ui.Control;
                blockIcons[i].Show(worldView.Atlas, id, Looks.Resolve(id, BlockLooks.Follow));
            }

            for (int i = 0; i < cells.Length; i++)
            {
                int index = page * PageSize + i;
                Cell cell = cells[i];
                cell.Frame.gameObject.SetActive(index < looks.Count);
                if (index >= looks.Count) continue;
                bool on = index == selected;
                cell.Frame.color = on ? Ui.Accent : Ui.Control;
                cell.Name.color = on ? Ui.Dark : Ui.Light;
                cell.Name.text = looks[index].Name;
                cell.Icon.Show(worldView.Atlas, block, looks[index]);
            }
        }
    }
}
