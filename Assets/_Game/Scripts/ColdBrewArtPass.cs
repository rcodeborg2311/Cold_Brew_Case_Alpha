using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdBrewCase
{
    // Visual-only, installed at runtime. No scene or gameplay script edits.
    // Run after RoomManager, HeatTag, VisualSymbol and GameFeel so that we
    // mirror their current visibility and sorting rather than replace their logic.
    [DefaultExecutionOrder(450)]
    public sealed class ColdBrewArtPass : MonoBehaviour
    {
        private const string ResourceRoot = "ColdBrewArt/";
        private const float FloorTileWorldSize = 2f;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private readonly List<Overlay> overlays = new List<Overlay>();
        private Shader shader;
        private RoomManager rooms;
        private sealed class Overlay
        {
            public MeshRenderer source, art;
            public Mesh mesh;
            public RoomZone room; // non-null for floors only
            public bool previousForceOff;
            public readonly List<MeshRenderer> extras = new List<MeshRenderer>();
            public readonly List<bool> extraOriginal = new List<bool>();
            public MaterialPropertyBlock properties;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        private static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Level00" && scene.name != "Level01" && scene.name != "Level02" &&
                scene.name != "Level03" && scene.name != "Level04") return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                GameManager game = root.GetComponentInChildren<GameManager>(true);
                if (game == null) continue;
                if (game.GetComponent<ColdBrewArtPass>() == null)
                    game.gameObject.AddComponent<ColdBrewArtPass>();
                return;
            }
        }

        private void Start()
        {
            GameManager game = GetComponent<GameManager>();
            if (game == null || game.rooms == null) { enabled = false; return; }
            rooms = game.rooms;
            shader = Resources.Load<Shader>(ResourceRoot + "ArtSurface");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Cold Brew art shader unavailable; original visuals retained.", this);
                enabled = false;
                return;
            }
            // Keep every room's original opaque fog floor; only substitute the visible face.
            foreach (RoomZone room in rooms.zones)
                if (room != null && room.floor != null)
                    AddOverlay(room.floor, FloorName(room.id), room);

            if (game.player != null)
                AddActor(game.player.transform, FindNormal(game.player.transform), "Detective", "Outline");

            // Includes both thieves in Level04, even if a director temporarily disables a script.
            foreach (ThiefController thief in FindObjectsByType<ThiefController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (thief.gameObject.scene != gameObject.scene) continue;
                HeatTag tag = thief.GetComponent<HeatTag>();
                AddActor(thief.transform, tag != null ? tag.normal : FindNormal(thief.transform),
                    "Robber", "Bag", "BagTop", "Bean");
            }
            foreach (GuardController guard in FindObjectsByType<GuardController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (guard.gameObject.scene != gameObject.scene) continue;
                HeatTag tag = guard.tag;
                AddActor(guard.transform, tag != null ? tag.normal : FindNormal(guard.transform), "Guard");
            }
            Sync();
        }

        private static GrayboxShape FindNormal(Transform root)
        {
            Transform normal = root.Find("Normal");
            return normal == null ? null : normal.GetComponent<GrayboxShape>();
        }

        private static string FloorName(RoomId id)
        {
            switch (id)
            {
                case RoomId.TrainingStart:
                case RoomId.Courtyard:
                case RoomId.BackAlley: return "Pavers";
                case RoomId.TrainingHideout:
                case RoomId.Hideout:
                case RoomId.Office:
                case RoomId.DistrictNorthEnd:
                case RoomId.DistrictEastEnd:
                case RoomId.DistrictSouthEnd:
                case RoomId.DistrictWestEnd: return "Wood";
                case RoomId.UpperLanding:
                case RoomId.StorageLoft:
                case RoomId.StorageRoom:
                case RoomId.LoadingBay: return "Concrete";
                default: return "Slate";
            }
        }

        private Material GetArtMaterial(string name, bool tiled)
        {
            if (materials.TryGetValue(name, out Material old)) return old;
            Texture2D texture = Resources.Load<Texture2D>(ResourceRoot + name);
            if (texture == null)
            {
                Debug.LogWarning("Missing Cold Brew art texture: " + name + "; original visual retained.", this);
                return null;
            }
            texture.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var mat = new Material(shader) { name = "Cold Brew Art / " + name };
            mat.SetTexture("_MainTex", texture);
            mat.SetColor(Tint, Color.white);
            materials.Add(name, mat);
            return mat;
        }

        private Overlay AddOverlay(GrayboxShape shape, string name, RoomZone room = null)
        {
            if (shape == null) return null;
            MeshRenderer source = shape.GetComponent<MeshRenderer>();
            Material material = GetArtMaterial(name, room != null);
            if (source == null || material == null) return null;
            var go = new GameObject("Art - " + name);
            go.layer = shape.gameObject.layer;
            go.transform.SetParent(shape.transform, false);
            // Match the normal shape exactly, including scale, rotation and pivot.
            var mesh = new Mesh { name = "Cold Brew Art Quad" };
            mesh.vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(.5f,-.5f),
                new Vector3(.5f,.5f), new Vector3(-.5f,.5f) };
            float u = room == null ? 1f : Mathf.Max(.01f, Mathf.Abs(shape.transform.lossyScale.x)) / FloorTileWorldSize;
            float v = room == null ? 1f : Mathf.Max(.01f, Mathf.Abs(shape.transform.lossyScale.y)) / FloorTileWorldSize;
            mesh.uv = new[] { Vector2.zero, new Vector2(u,0), new Vector2(u,v), new Vector2(0,v) };
            mesh.triangles = new[] { 0,2,1, 0,3,2 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer art = go.AddComponent<MeshRenderer>();
            art.sharedMaterial = material;
            art.sortingLayerID = source.sortingLayerID;
            art.sortingOrder = source.sortingOrder;
            art.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            art.receiveShadows = false;
            art.enabled = false;
            var overlay = new Overlay { source = source, art = art, mesh = mesh,
                room = room, previousForceOff = source.forceRenderingOff,
                properties = new MaterialPropertyBlock() };
            overlays.Add(overlay);
            return overlay;
        }

        private void AddActor(Transform root, GrayboxShape shape, string texture, params string[] cosmeticNames)
        {
            Overlay overlay = AddOverlay(shape, texture);
            if (overlay == null) return;
            // Only hide GameFeel's cosmetic mesh extras, never the objects or their scripts.
            // Bag is already painted into the robber sprite; outline is painted into the detective.
            foreach (string name in cosmeticNames)
            {
                Transform extra = root.Find(name);
                if (extra == null) continue;
                MeshRenderer renderer = extra.GetComponent<MeshRenderer>();
                if (renderer == null || extra.GetComponent<GrayboxShape>() == null) continue;
                overlay.extras.Add(renderer);
                overlay.extraOriginal.Add(renderer.forceRenderingOff);
            }
        }

        private void LateUpdate() => Sync();

        private void Sync()
        {
            foreach (Overlay o in overlays)
            {
                if (o.source == null || o.art == null) continue;
                bool visible = o.source.enabled && o.source.gameObject.activeInHierarchy && !o.previousForceOff;
                if (o.room != null) visible &= rooms.IsVisible(o.room.id);
                o.art.sortingLayerID = o.source.sortingLayerID;
                o.art.sortingOrder = o.source.sortingOrder;
                o.art.enabled = visible;
                // Do not change source.enabled, which HeatTag/GameFeel use as visibility state.
                // Unseen floors must keep rendering their original dark occlusion at order 180.
                o.source.forceRenderingOff = o.previousForceOff || visible;
                Color tint = o.room != null && o.room.id != rooms.Current
                    ? new Color(.56f,.66f,.76f,1f) : Color.white;
                o.properties.SetColor(Tint, tint);
                o.art.SetPropertyBlock(o.properties);
                for (int i = 0; i < o.extras.Count; i++)
                    if (o.extras[i] != null) o.extras[i].forceRenderingOff = o.extraOriginal[i] || visible;
            }
        }

        private void OnEnable() { if (overlays.Count > 0) Sync(); }
        private void OnDisable()
        {
            foreach (Overlay o in overlays)
            {
                if (o.source != null) o.source.forceRenderingOff = o.previousForceOff;
                if (o.art != null) o.art.enabled = false;
                for (int i = 0; i < o.extras.Count; i++)
                    if (o.extras[i] != null) o.extras[i].forceRenderingOff = o.extraOriginal[i];
            }
        }
        private void OnDestroy()
        {
            foreach (Overlay o in overlays)
            {
                if (o.art != null) Destroy(o.art.gameObject);
                if (o.mesh != null) Destroy(o.mesh);
            }
            foreach (Material mat in materials.Values) if (mat != null) Destroy(mat);
        }
    }
}
