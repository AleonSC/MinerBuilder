using UnityEngine;

namespace MinerBuilder
{
    /// <summary>The box in the corner that F3 opens, with the position, biome, light and so on.</summary>
    public sealed class InfoPanel
    {
        const float SecondsBetweenTexts = 0.1f;
        const float Margin = 20f;
        static readonly Vector2 Size = new Vector2(600f, 290f), Corner = new Vector2(0f, 1f);

        readonly WorldView worldView;
        readonly PlayerController player;
        readonly BlockInteractor interactor;
        readonly RectTransform panel;
        readonly UnityEngine.UI.Text text;
        float frameSeconds, nextText;

        /// <summary>Starts hidden.</summary>
        public InfoPanel(Transform parent, WorldView worldView, PlayerController player, BlockInteractor interactor)
        {
            this.worldView = worldView;
            this.player = player;
            this.interactor = interactor;
            panel = Ui.AddImage("Info", parent, Corner, Vector2.zero, Size, Ui.Panel).rectTransform;
            panel.pivot = Corner;
            text = Ui.AddText("Text", panel, Ui.Center, Vector2.zero, Vector2.zero, 24, TextAnchor.UpperLeft);
            Ui.Stretch(text.rectTransform, 14f);
            panel.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            frameSeconds = Time.unscaledDeltaTime;
            nextText = 0f;
        }

        /// <summary>Call every frame.</summary>
        /// <param name="top">How much room to leave above the box.</param>
        public void Tick(float top)
        {
            if (!panel.gameObject.activeSelf) return;
            panel.anchoredPosition = new Vector2(Margin, -Margin - top);
            // Evened out, or the number would jump about too much to read.
            frameSeconds = Mathf.Lerp(frameSeconds, Time.unscaledDeltaTime, 0.05f);
            if (Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + SecondsBetweenTexts;

            VoxelHit? target = interactor.TryGetTarget(out VoxelHit hit) ? hit : (VoxelHit?)null;
            Transform body = player.transform;
            text.text = $"FPS: {Mathf.RoundToInt(1f / Mathf.Max(frameSeconds, 0.0001f))}\n"
                + PlaceInfo.Describe(worldView.World, worldView.Land, body.position, body.eulerAngles.y, target)
                + $"\nSeed: {worldView.State.Seed}";
        }
    }
}
