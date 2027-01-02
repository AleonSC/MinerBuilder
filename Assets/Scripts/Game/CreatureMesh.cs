using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Draws animals or monsters, all in one mesh, with pictures from a folder in Assets/Resources.</summary>
    public sealed class CreatureMesh
    {
        const int Size = AnimalModels.PictureSize;
        // Any fewer pixels and the parts of an animal would blend together.
        const int MipCount = 3;

        readonly WorldView worldView;
        readonly AnimalModels models;
        readonly Texture2D texture;
        readonly Material material;
        readonly LooseMesh mesh;

        public CreatureMesh(string folder, IReadOnlyList<AnimalKind> kinds, WorldView worldView, Transform parent)
        {
            this.worldView = worldView;
            models = new AnimalModels(kinds);
            texture = LoadPictures(folder);
            material = new Material(worldView.BlockMaterial) { mainTexture = texture };
            mesh = new LooseMesh(folder, parent, material);
        }

        public void Draw(IReadOnlyList<Animal> all, Vector3 near)
        {
            mesh.Begin(near);
            for (int i = 0; i < all.Count; i++)
            {
                Animal animal = all[i];
                mesh.Data.Light = worldView.World.Light.Blend(animal.Box.center);
                // The shader makes it red while it hurts.
                if (animal is Monster monster) mesh.Data.Light.b = (byte)(monster.Flash * 255f);
                models.Add(mesh.Data, animal, animal.Position - mesh.Origin);
            }
            mesh.End();
        }

        public void Destroy()
        {
            mesh.Destroy();
            Object.Destroy(material);
            Object.Destroy(texture);
        }

        Texture2D LoadPictures(string folder)
        {
            int count = models.Pictures.Count;
            var all = new Texture2D(Size, Size * count, TextureFormat.RGBA32, MipCount, false)
            {
                name = folder,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int i = 0; i < count; i++)
            {
                var picture = Resources.Load<Texture2D>($"{folder}/{models.Pictures[i]}");
                if (picture != null && picture.isReadable && picture.width == Size && picture.height == Size)
                    // The first one is at the top.
                    all.SetPixels32(0, (count - 1 - i) * Size, Size, Size, picture.GetPixels32());
                else Debug.LogError($"Texture '{folder}/{models.Pictures[i]}' must be a readable {Size}x{Size} PNG in Assets/Resources.");
            }
            all.Apply(updateMipmaps: true);
            return all;
        }
    }
}
