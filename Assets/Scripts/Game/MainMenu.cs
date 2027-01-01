using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>The first screen: pick, make or delete a world. Builds its own canvas.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        const int Rows = 5;

        sealed class Row
        {
            public GameObject Root;
            public UnityEngine.UI.Text Name, Played;
        }

        static readonly Vector2 PanelPosition = new Vector2(0f, -70f);

        readonly Row[] rows = new Row[Rows];
        List<string> worlds = new List<string>();
        GameObject home, controls, list, create, confirm;
        GameObject pager;
        UnityEngine.UI.Text pageLabel, listMessage, createProblem, confirmTitle, confirmMessage;
        UnityEngine.UI.InputField nameField;
        Texture2D landscape;
        string toDelete;
        int page;

        int LastPage => Mathf.Max(0, worlds.Count - 1) / Rows;

        void Start()
        {
            // The game locks the mouse.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Ui.AddCanvas(gameObject, order: 0);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();
            BuildBackground();
            BuildHome();
            controls = Ui.AddControls(transform, PanelPosition, () => Show(home));
            BuildList();
            BuildCreate();
            BuildConfirm();
            Show(home);
        }

        void OnDestroy()
        {
            Destroy(landscape);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (confirm.activeSelf || (create.activeSelf && worlds.Count > 0)) ShowWorlds();
            else Show(home);
        }

        void Show(GameObject shown)
        {
            foreach (GameObject each in new[] { home, controls, list, create, confirm }) each.SetActive(each == shown);
        }

        // Choosing a world

        void Play()
        {
            ShowWorlds();
            if (worlds.Count == 0) ShowCreate();
        }

        void ShowWorlds()
        {
            worlds = WorldList.All();
            Show(list);
            TurnPage(0);
        }

        void TurnPage(int by)
        {
            page = Mathf.Clamp(page + by, 0, LastPage);
            pager.SetActive(LastPage > 0);
            pageLabel.text = $"{page + 1} of {LastPage + 1}";
            listMessage.text = worlds.Count == 0 ? "No worlds yet" : "";
            for (int i = 0; i < Rows; i++)
            {
                int index = page * Rows + i;
                rows[i].Root.SetActive(index < worlds.Count);
                if (index >= worlds.Count) continue;
                rows[i].Name.text = worlds[index];
                rows[i].Played.text = WorldList.LastPlayed(worlds[index]).ToString("g");
            }
        }

        // Making one

        void ShowCreate()
        {
            Show(create);
            createProblem.text = "";
            nameField.text = WorldNames.Free(worlds);
            nameField.ActivateInputField();
        }

        void Create()
        {
            string world = WorldNames.Clean(nameField.text);
            createProblem.text = WorldNames.Problem(world, worlds);
            if (createProblem.text == "") WorldList.Open(world);
        }

        // Deleting one

        void ShowConfirm(string world)
        {
            toDelete = world;
            confirmTitle.text = $"Delete {world}?";
            confirmMessage.text = "Everything in this world will be gone for good.";
            Show(confirm);
        }

        void Delete()
        {
            if (WorldList.Delete(toDelete)) ShowWorlds();
            else confirmMessage.text = "Some of its files couldn't be deleted. Close anything that is using them and try again.";
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Building

        void BuildBackground()
        {
            landscape = MenuLandscape.Draw();
            var background = Ui.Add<UnityEngine.UI.RawImage>("Background", transform, Ui.Center, Vector2.zero, Vector2.zero);
            background.texture = landscape;
            var fitter = background.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectRatio = landscape.width / (float)landscape.height;
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;

            UnityEngine.UI.Text title = Ui.AddShadowText("Title", transform, Ui.Center, new Vector2(0f, 360f), new Vector2(1400f, 150f), 110, TextAnchor.MiddleCenter);
            title.text = "MinerBuilder";
            title.GetComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(5f, -5f);
        }

        void BuildHome()
        {
            home = new GameObject("Home", typeof(RectTransform));
            home.transform.SetParent(transform, false);
            var size = new Vector2(440f, 72f);
            Ui.AddTextButton("Play", home.transform, new Vector2(0f, 90f), size, Ui.Accent, Play);
            Ui.AddTextButton("Controls", home.transform, new Vector2(0f, 0f), size, Ui.Control, () => Show(controls));
            Ui.AddTextButton("Quit game", home.transform, new Vector2(0f, -90f), size, Ui.Control, Quit);
            Ui.AddVolume(home.transform, new Vector2(0f, -170f));
        }

        void BuildList()
        {
            Transform panel = AddPage("Worlds", new Vector2(800f, 640f), out list);
            Ui.AddText("Heading", panel, Ui.Center, new Vector2(0f, 270f), new Vector2(740f, 60f), 36, TextAnchor.MiddleLeft).text = "Choose a world";
            listMessage = Ui.AddText("Message", panel, Ui.Center, new Vector2(0f, 50f), new Vector2(740f, 60f), 26, TextAnchor.MiddleCenter);
            for (int i = 0; i < Rows; i++) rows[i] = AddRow(panel, i);

            pager = new GameObject("Pages", typeof(RectTransform));
            pager.transform.SetParent(panel, false);
            var arrow = new Vector2(60f, 48f);
            Ui.AddTextButton("<", pager.transform, new Vector2(-110f, -192f), arrow, Ui.Control, () => TurnPage(-1));
            pageLabel = Ui.AddText("Page", pager.transform, Ui.Center, new Vector2(0f, -192f), new Vector2(150f, 48f), 22, TextAnchor.MiddleCenter);
            Ui.AddTextButton(">", pager.transform, new Vector2(110f, -192f), arrow, Ui.Control, () => TurnPage(1));

            AddBottomButtons(panel, -265f, "Back", () => Show(home), "New world", ShowCreate, Ui.Accent);
        }

        Row AddRow(Transform panel, int index)
        {
            var row = new Row { Root = new GameObject($"World {index + 1}", typeof(RectTransform)) };
            row.Root.transform.SetParent(panel, false);
            ((RectTransform)row.Root.transform).anchoredPosition = new Vector2(0f, 195f - index * 74f);

            row.Name = Ui.AddTextButton("Play", row.Root.transform, new Vector2(-60f, 0f), new Vector2(620f, 64f), Ui.Control, () => WorldList.Open(worlds[page * Rows + index]));
            row.Name.alignment = TextAnchor.MiddleLeft;
            row.Name.supportRichText = false;
            // A folder that was renamed by hand can have any length.
            row.Name.resizeTextForBestFit = true;
            row.Name.resizeTextMinSize = 12;
            row.Name.resizeTextMaxSize = 26;
            row.Name.rectTransform.offsetMin = new Vector2(20f, 4f);
            row.Name.rectTransform.offsetMax = new Vector2(-230f, -4f);
            row.Played = Ui.AddText("Played", row.Name.transform.parent, Ui.Center, new Vector2(190f, 0f), new Vector2(210f, 56f), 20, TextAnchor.MiddleRight);

            Ui.AddTextButton("Delete", row.Root.transform, new Vector2(315f, 0f), new Vector2(110f, 64f), Ui.Control, () => ShowConfirm(worlds[page * Rows + index]));
            return row;
        }

        void BuildCreate()
        {
            Transform panel = AddPage("New World", new Vector2(800f, 380f), out create);
            Ui.AddText("Heading", panel, Ui.Center, new Vector2(0f, 140f), new Vector2(740f, 60f), 36, TextAnchor.MiddleLeft).text = "Name your new world";
            nameField = Ui.AddInputField("Name", panel, new Vector2(0f, 50f), new Vector2(740f, 64f), WorldNames.MaxLength, Create);
            nameField.onValidateInput = (text, position, letter) => WorldNames.IsAllowed(letter) ? letter : '\0';
            createProblem = Ui.AddText("Problem", panel, Ui.Center, new Vector2(0f, -25f), new Vector2(740f, 50f), 22, TextAnchor.MiddleLeft);
            createProblem.color = Ui.Accent;
            // With no worlds to go back to, Back leads home.
            AddBottomButtons(panel, -135f, "Back", () => Show(worlds.Count > 0 ? list : home), "Create and play", Create, Ui.Accent);
        }

        void BuildConfirm()
        {
            Transform panel = AddPage("Delete World", new Vector2(800f, 340f), out confirm);
            confirmTitle = Ui.AddText("Heading", panel, Ui.Center, new Vector2(0f, 110f), new Vector2(740f, 80f), 34, TextAnchor.MiddleLeft);
            confirmTitle.supportRichText = false;
            confirmTitle.resizeTextForBestFit = true;
            confirmTitle.resizeTextMaxSize = 34;
            confirmMessage = Ui.AddText("Message", panel, Ui.Center, new Vector2(0f, 15f), new Vector2(740f, 80f), 24, TextAnchor.MiddleLeft);
            AddBottomButtons(panel, -115f, "Cancel", ShowWorlds, "Delete for good", Delete, Ui.Danger);
        }

        Transform AddPage(string label, Vector2 size, out GameObject root)
        {
            Transform panel = Ui.AddPanel(label, transform, PanelPosition, size);
            root = panel.gameObject;
            return panel;
        }

        static void AddBottomButtons(Transform panel, float y, string back, Action onBack, string go, Action onGo, Color color)
        {
            Ui.AddTextButton(back, panel, new Vector2(-260f, y), new Vector2(220f, 64f), Ui.Control, onBack);
            Ui.AddTextButton(go, panel, new Vector2(120f, y), new Vector2(500f, 64f), color, onGo);
        }
    }
}
