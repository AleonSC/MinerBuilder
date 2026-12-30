using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MinerBuilder
{
    /// <summary>Shown while the mouse is free: the controls, and the list of worlds.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        const int Rows = 4;

        [SerializeField] PlayerController player;
        [SerializeField] WorldSaver saver;

        readonly UnityEngine.UI.Text[] rows = new UnityEngine.UI.Text[Rows];
        List<string> worlds = new List<string>();
        GameObject screen;
        UnityEngine.UI.Text pageLabel, status;
        int page;

        void Start()
        {
            Ui.AddCanvas(gameObject, order: 5);
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Ui.EnsureEventSystem();
            Build();
            screen.SetActive(false);
        }

        void Update()
        {
            bool paused = !player.HasControl && !player.InMenu;
            if (paused == screen.activeSelf) return;
            screen.SetActive(paused);
            if (!paused) return;

            bool saved = saver.Save();
            status.text = saved ? "World saved" : saver.Problem;
            worlds = WorldList.All();
            page = Mathf.Max(0, worlds.IndexOf(WorldList.Current)) / Rows;
            Refresh();
        }

        void Build()
        {
            // The whole backdrop is a button, so a click anywhere off the panel goes back to the game.
            UnityEngine.UI.Button backdrop = Ui.AddButton("Backdrop", transform, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f), player.Resume);
            backdrop.transition = UnityEngine.UI.Selectable.Transition.None;
            Ui.Stretch((RectTransform)backdrop.transform, 0f);
            screen = backdrop.gameObject;
            Transform root = screen.transform;

            Ui.AddText("Title", root, Ui.Center, new Vector2(0f, 370f), new Vector2(900f, 70f), 48, TextAnchor.MiddleCenter).text = "Click to play";
            Ui.AddText("Controls", root, Ui.Center, new Vector2(0f, 220f), new Vector2(1200f, 200f), 28, TextAnchor.MiddleCenter).text =
                "WASD move   Shift sprint   Space jump\nHold left mouse to mine   Right mouse to place or open a chest\n1-9 or scroll to pick a block   C to chisel voxels   E to make things\nF to change how blocks look   Esc to free the mouse";

            UnityEngine.UI.Image panel = Ui.AddImage("Worlds", root, Ui.Center, new Vector2(0f, -145f), new Vector2(560f, 450f), Ui.SolidPanel);
            panel.raycastTarget = true;
            Transform list = panel.transform;
            Ui.AddText("Heading", list, Ui.Center, new Vector2(0f, 185f), new Vector2(500f, 50f), 32, TextAnchor.MiddleLeft).text = "Worlds";

            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                rows[i] = Ui.AddTextButton($"World Row {i + 1}", list, new Vector2(0f, 125f - i * 60f), new Vector2(500f, 52f), Ui.Control,
                    () => Open(worlds[page * Rows + row]));
            }

            Ui.AddTextButton("<", list, new Vector2(-225f, -115f), new Vector2(50f, 44f), Ui.Control, () => TurnPage(-1));
            pageLabel = Ui.AddText("Page", list, Ui.Center, new Vector2(-137f, -115f), new Vector2(110f, 44f), 22, TextAnchor.MiddleCenter);
            Ui.AddTextButton(">", list, new Vector2(-49f, -115f), new Vector2(50f, 44f), Ui.Control, () => TurnPage(1));
            Ui.AddTextButton("New world", list, new Vector2(0f, -180f), new Vector2(500f, 56f), Ui.Accent, () => Open(WorldList.NewName()));

            status = Ui.AddText("Status", root, Ui.Center, new Vector2(0f, -410f), new Vector2(1300f, 60f), 24, TextAnchor.MiddleCenter);
        }

        void Open(string world)
        {
            if (world == WorldList.Current)
            {
                player.Resume();
                return;
            }

            // Leaving without a save would lose work. A world that can't be read has none to lose.
            if (!saver.Save() && saver.CanSave)
            {
                status.text = saver.Problem;
                return;
            }
            WorldList.Current = world;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void TurnPage(int by)
        {
            page = Mathf.Clamp(page + by, 0, (worlds.Count - 1) / Rows);
            Refresh();
        }

        void Refresh()
        {
            pageLabel.text = $"{page + 1} of {(worlds.Count - 1) / Rows + 1}";
            for (int i = 0; i < Rows; i++)
            {
                int index = page * Rows + i;
                rows[i].transform.parent.gameObject.SetActive(index < worlds.Count);
                if (index < worlds.Count)
                    rows[i].text = worlds[index] == WorldList.Current ? $"{worlds[index]} (open now)" : worlds[index];
            }
        }
    }
}
