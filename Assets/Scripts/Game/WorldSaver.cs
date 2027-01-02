using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Saves the world every few seconds, when the game is paused and when it closes.</summary>
    public sealed class WorldSaver : MonoBehaviour
    {
        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] BlockInteractor interactor;
        [SerializeField, Min(1f)] float secondsBetweenSaves = 15f;
        [SerializeField, Range(1, 32)] int chunksPerFrame = 2;

        // Chunks that the save every few seconds still has to write.
        readonly Queue<Vector2Int> waiting = new Queue<Vector2Int>();
        float nextSave;
        string failure = "";

        /// <summary>What to tell the player if saving isn't working, otherwise empty.</summary>
        public string Problem => worldView.CanSave ? failure
            : $"{WorldList.Current} couldn't be read, so nothing here will be saved. Its files were left alone.";

        /// <summary>False if this world's files couldn't be read and are being left alone.</summary>
        public bool CanSave => worldView.CanSave;

        void Start()
        {
            nextSave = Time.unscaledTime + secondsBetweenSaves;
        }

        void Update()
        {
            if (Time.unscaledTime >= nextSave)
            {
                nextSave = Time.unscaledTime + secondsBetweenSaves;
                waiting.Clear();
                if (worldView.CanSave && Write(SaveState))
                    foreach (Vector2Int coord in worldView.World.Unsaved) waiting.Enqueue(coord);
            }
            // Water that flows can change a lot of chunks, so they take turns.
            for (int i = 0; i < chunksPerFrame && waiting.Count > 0; i++)
            {
                Vector2Int coord = waiting.Dequeue();
                if (!Write(() => SaveChunk(coord))) waiting.Clear();
            }
        }

        void OnApplicationQuit()
        {
            Save();
        }

        /// <summary>Writes the player and every changed chunk. Returns false if something couldn't be written.</summary>
        public bool Save()
        {
            nextSave = Time.unscaledTime + secondsBetweenSaves;
            waiting.Clear();
            return worldView.CanSave && Write(() =>
            {
                SaveState();
                foreach (Vector2Int coord in new List<Vector2Int>(worldView.World.Unsaved)) SaveChunk(coord);
            });
        }

        void SaveState()
        {
            WorldState state = worldView.State;
            player.SaveTo(state);
            interactor.SaveTo(state);
            state.Drops = worldView.World.Drops.List();
            state.Age = worldView.World.Growth.Age;
            worldView.Folder.SaveState(state);
        }

        void SaveChunk(Vector2Int coord)
        {
            worldView.Folder.SaveChunk(coord, worldView.World.GetChunk(coord));
            worldView.World.MarkSaved(coord);
        }

        bool Write(Action save)
        {
            try
            {
                save();
                failure = "";
                return true;
            }
            catch (Exception e) when (WorldFolder.IsFileProblem(e))
            {
                // Whatever wasn't written stays marked, so the next save tries it again.
                Debug.LogError($"Couldn't save {WorldList.Current}: {e}");
                failure = $"Couldn't save the world. Trying again soon. ({e.Message})";
                return false;
            }
        }
    }
}
