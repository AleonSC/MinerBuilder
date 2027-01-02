using UnityEngine;
using UnityEngine.InputSystem;

namespace MinerBuilder
{
    /// <summary>Opens with Escape, or when the window loses focus. The game stands still and is saved.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] WorldSaver saver;

        GameObject screen, main, controls;
        UnityEngine.UI.Text world, status;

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
            // The Escape that pauses the game gets here in the same frame, so it must not reach the lines below.
            if (player.Paused != screen.activeSelf)
            {
                if (player.Paused) Open();
                else screen.SetActive(false);
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (!player.Paused || keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (controls.activeSelf) ShowControls(false);
            else player.Resume();
        }

        void Open()
        {
            screen.SetActive(true);
            ShowControls(false);
            world.text = WorldList.Current;
            status.text = saver.Save() ? "World saved" : saver.Problem;
        }

        void Build()
        {
            UnityEngine.UI.Image backdrop = Ui.AddImage("Backdrop", transform, Ui.Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            backdrop.raycastTarget = true;
            Ui.Stretch(backdrop.rectTransform, 0f);
            screen = backdrop.gameObject;

            Transform panel = Ui.AddPanel("Pause", screen.transform, Vector2.zero, new Vector2(560f, 690f));
            main = panel.gameObject;
            Ui.AddText("Title", panel, Ui.Center, new Vector2(0f, 272f), new Vector2(500f, 70f), 48, TextAnchor.MiddleCenter).text = "Paused";
            world = Ui.AddText("World", panel, Ui.Center, new Vector2(0f, 217f), new Vector2(500f, 40f), 24, TextAnchor.MiddleCenter);
            world.supportRichText = false;
            var size = new Vector2(440f, 64f);
            Ui.AddTextButton("Resume", panel, new Vector2(0f, 142f), size, Ui.Accent, player.Resume);
            Ui.AddTextButton("Controls", panel, new Vector2(0f, 62f), size, Ui.Control, () => ShowControls(true));
            Ui.AddTextButton("Save and quit to main menu", panel, new Vector2(0f, -18f), size, Ui.Control, Quit);
            Ui.AddVolume(panel, new Vector2(0f, -85f));
            Ui.AddSetting("Fog distance", panel, new Vector2(0f, -125f), FogSetting.Slider, value => FogSetting.Slider = value);
            Ui.AddChoice("Shadows", panel, new Vector2(0f, -168f), ShadowSetting.Names, ShadowSetting.Level, value => ShadowSetting.Level = value);
            Ui.AddChoice("Head bob", panel, new Vector2(0f, -211f), BobSetting.Names, BobSetting.On ? 1 : 0, value => BobSetting.On = value == 1);
            status = Ui.AddText("Status", panel, Ui.Center, new Vector2(0f, -287f), new Vector2(520f, 90f), 20, TextAnchor.MiddleCenter);

            controls = Ui.AddControls(screen.transform, Vector2.zero, () => ShowControls(false));
        }

        void ShowControls(bool show)
        {
            controls.SetActive(show);
            main.SetActive(!show);
        }

        void Quit()
        {
            // Leaving without a save would lose work. A world that can't be read has none to lose.
            if (!saver.Save() && saver.CanSave) status.text = saver.Problem;
            else WorldList.Leave();
        }
    }
}
