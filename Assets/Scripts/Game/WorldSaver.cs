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
            if (Time.unscaledTime >= nextSave) Save();
        }

        void OnApplicationQuit()
        {
            Save();
        }

        /// <summary>Writes the player and every changed chunk. Returns false if something couldn't be written.</summary>
        public bool Save()
        {
            nextSave = Time.unscaledTime + secondsBetweenSaves;
            if (!worldView.CanSave) return false;

            try
            {
                WorldState state = worldView.State;
                player.SaveTo(state);
                interactor.SaveTo(state);
                state.Drops = worldView.World.Drops.List();
                worldView.Folder.SaveState(state);

                foreach (Vector2Int coord in new List<Vector2Int>(worldView.World.Unsaved))
                {
                    worldView.Folder.SaveChunk(coord, worldView.World.GetChunk(coord));
                    worldView.World.MarkSaved(coord);
                }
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
