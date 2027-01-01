using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Runs the animals around the player and draws them, all in one mesh.</summary>
    public sealed class AnimalView : MonoBehaviour
    {
        const int Size = AnimalModels.PictureSize;
        // Any fewer pixels and the parts of an animal would blend together.
        const int MipCount = 3;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        readonly AnimalModels models = new AnimalModels();
        Animals animals;
        LooseMesh mesh;
        Texture2D texture;
        Material material;

        void Start()
        {
            animals = new Animals(worldView.World, new System.Random());
            texture = LoadPictures();
            material = new Material(worldView.BlockMaterial) { mainTexture = texture };
            mesh = new LooseMesh("Animals", transform, material);
        }

        void OnDestroy()
        {
            mesh?.Destroy();
            Destroy(material);
            Destroy(texture);
        }

        void Update()
        {
            if (player.Paused) return;
            // A long hitch must not turn into one huge step.
            animals.Tick(Mathf.Min(Time.deltaTime, 0.05f), player.transform.position, player.transform.forward);

            mesh.Begin(player.transform.position);
            foreach (Animal animal in animals.All) models.Add(mesh.Data, animal, animal.Position - mesh.Origin);
            mesh.End();
        }

        Texture2D LoadPictures()
        {
            int count = models.Pictures.Count;
            var all = new Texture2D(Size, Size * count, TextureFormat.RGBA32, MipCount, false)
            {
                name = "Animals",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int i = 0; i < count; i++)
            {
                var picture = Resources.Load<Texture2D>($"Animals/{models.Pictures[i]}");
                if (picture != null && picture.isReadable && picture.width == Size && picture.height == Size)
                    // The first one is at the top.
                    all.SetPixels32(0, (count - 1 - i) * Size, Size, Size, picture.GetPixels32());
                else Debug.LogError($"Texture 'Animals/{models.Pictures[i]}' must be a readable {Size}x{Size} PNG in Assets/Resources.");
            }
            all.Apply(updateMipmaps: true);
            return all;
        }
    }
}
