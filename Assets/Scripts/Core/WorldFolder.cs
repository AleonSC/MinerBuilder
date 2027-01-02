using System;
using System.IO;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// One saved world on disk: world.dat plus a file for each chunk the player has changed.
    /// Untouched chunks are not stored, because the seed makes them again.
    /// </summary>
    public sealed class WorldFolder
    {
        readonly string path;
        readonly BlockLooks looks;

        const string StateFile = "world.dat";

        string StatePath => Path.Combine(path, StateFile);
        string BackupPath => StatePath + ".bak";
        string ChunkPath(Vector2Int coord) => Path.Combine(path, "chunks", $"{coord.x}.{coord.y}.chunk");

        public WorldFolder(string path, BlockLooks looks)
        {
            this.path = path;
            this.looks = looks;
        }

        /// <summary>When the world in this folder was last saved, or when the folder changed if it has no world file.</summary>
        public static DateTime LastSaved(string path)
        {
            string state = Path.Combine(path, StateFile);
            return File.Exists(state) ? File.GetLastWriteTime(state) : Directory.GetLastWriteTime(path);
        }

        /// <summary>Returns null for a new world. Throws if there is a save that can't be read.</summary>
        public WorldState LoadState()
        {
            if (!File.Exists(StatePath) && !File.Exists(BackupPath))
            {
                // Chunks without a world file belong to a save we must not build over.
                if (Directory.Exists(Path.Combine(path, "chunks"))) throw new InvalidDataException("world.dat is missing.");
                return null;
            }

            try
            {
                return ReadState(StatePath);
            }
            catch (Exception e) when (IsFileProblem(e) && File.Exists(BackupPath))
            {
                return ReadState(BackupPath);
            }
        }

        public void SaveState(WorldState state)
        {
            Write(StatePath, BackupPath, stream =>
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) state.Write(writer, looks);
            });
        }

        /// <summary>True if the player changed this chunk, so it is stored here.</summary>
        public bool HasChunk(Vector2Int coord) => File.Exists(ChunkPath(coord));

        /// <summary>
        /// Returns false if this chunk was never saved. Throws if its file can't be read.
        /// <paramref name="generate"/> makes the ground below chunks from before worlds were taller.
        /// </summary>
        public bool TryLoadChunk(Vector2Int coord, Chunk chunk, Action<Chunk, Vector2Int> generate)
        {
            string file = ChunkPath(coord);
            if (!File.Exists(file)) return false;
            using (FileStream stream = File.OpenRead(file)) ChunkCodec.Read(stream, chunk, looks, fresh => generate(fresh, coord));
            return true;
        }

        public void SaveChunk(Vector2Int coord, Chunk chunk) =>
            Write(ChunkPath(coord), null, stream => ChunkCodec.Write(stream, chunk, looks));

        /// <summary>Keeps a copy of a chunk file that can't be read, before anything overwrites it.</summary>
        public void SetAsideChunk(Vector2Int coord) => File.Copy(ChunkPath(coord), ChunkPath(coord) + ".damaged", overwrite: true);

        /// <summary>True for the errors that a missing, locked or damaged file can cause.</summary>
        public static bool IsFileProblem(Exception e) =>
            e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is FormatException;

        WorldState ReadState(string file)
        {
            using (var reader = new BinaryReader(File.OpenRead(file))) return WorldState.Read(reader, looks);
        }

        // Writes beside the old file and swaps at the end, so a crash half way never costs the old save.
        static void Write(string file, string backup, Action<Stream> write)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temporary = file + ".tmp";
            using (FileStream stream = File.Create(temporary))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(file)) File.Replace(temporary, file, backup);
            else File.Move(temporary, file);
        }
    }
}
