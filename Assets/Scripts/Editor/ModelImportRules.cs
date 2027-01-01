// Import rules for character FBX files: Humanoid rigs so the CC0 Quaternius clips (UAL) retarget onto
// the Meshy player (Mixamo bone names), in-place looping clips, and normal maps marked as such.
// Textures under Assets/Art are GPU compressed per platform (ASTC Android, DXT WebGL).
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public class ModelImportRules : AssetPostprocessor
    {
        // bump when the rules change: the CI Library cache otherwise keeps textures imported under the old rules
        // (2: cutout coverage, 4x4 ASTC alpha maps, anisotropic building walls)
        // (5: reduced streetwear rigs map Mixamo body bones only. The automatic pass was treating the
        // generic hand chains as fingers.)
        public override uint GetVersion() => 11;   // 11: skyline facades stay 1024 and ASTC 6x6, including the glass maps
        // Building and vehicle GLBs are finished by Sovereign Assets (tools/sa_mesh_integrity.py) and by
        // MeshIntegrityFix at scene build: welded glass, outward panes, no torn window or lamp triangles.
        // Mesh compression stays off for those files (SceneBuilder.Compress, MeshMerge.Save compress false).
        static bool IsCharacter(string p) => p.StartsWith("Assets/Art/Models/Characters/") && p.EndsWith(".fbx");
        static bool IsClips(string p) => p.StartsWith("Assets/Art/Animations/") && p.EndsWith(".fbx");

        // 22 Mixamo body bones. No finger slots: the generic hand chains are not fingers.
        static readonly (string human, string bone)[] ReducedBody =
        {
            ("Hips", "mixamorig:Hips"),
            ("Spine", "mixamorig:Spine"),
            ("Chest", "mixamorig:Spine1"),
            ("UpperChest", "mixamorig:Spine2"),
            ("Neck", "mixamorig:Neck"),
            ("Head", "mixamorig:Head"),
            ("LeftShoulder", "mixamorig:LeftShoulder"),
            ("LeftUpperArm", "mixamorig:LeftArm"),
            ("LeftLowerArm", "mixamorig:LeftForeArm"),
            ("LeftHand", "mixamorig:LeftHand"),
            ("RightShoulder", "mixamorig:RightShoulder"),
            ("RightUpperArm", "mixamorig:RightArm"),
            ("RightLowerArm", "mixamorig:RightForeArm"),
            ("RightHand", "mixamorig:RightHand"),
            ("LeftUpperLeg", "mixamorig:LeftUpLeg"),
            ("LeftLowerLeg", "mixamorig:LeftLeg"),
            ("LeftFoot", "mixamorig:LeftFoot"),
            ("LeftToes", "mixamorig:LeftToeBase"),
            ("RightUpperLeg", "mixamorig:RightUpLeg"),
            ("RightLowerLeg", "mixamorig:RightLeg"),
            ("RightFoot", "mixamorig:RightFoot"),
            ("RightToes", "mixamorig:RightToeBase"),
        };

        static bool IsReducedRig(string path)
        {
            string file = Path.GetFileName(path);
            return file == "blue-rp-m-1.fbx" || file == "ped-rp-m-2.fbx" || file == "ped-rp-m-3.fbx" || file == "ped-rp-f-4.fbx";
        }

        void OnPreprocessModel()
        {
            if (!(assetImporter is ModelImporter m) || !(IsCharacter(assetPath) || IsClips(assetPath))) return;
            m.animationType = ModelImporterAnimationType.Human;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // Mixamo names fill the muscle map. A bone whose name is not a Mixamo limb stays in the
            // skeleton and is not a human bone. orange-rp-f-1's eight cloth and hip helpers are children
            // of the limb bones, beside the next Mixamo bone, so they do not sit in the human chain.
            // blue-rp-m-1, ped-rp-m-2, ped-rp-m-3, and ped-rp-f-4 keep 22 Mixamo body bones and six generic
            // hand bones (Bone_012 through Bone_014, Bone_019 through Bone_021) under the hands. The
            // automatic pass maps those chains as fingers, so these four get an explicit body map.
            if (IsReducedRig(assetPath)) MapReducedBody(m);
            m.materialImportMode = ModelImporterMaterialImportMode.None; // materials are made by PlayerBuilder
            m.importAnimation = IsClips(assetPath);
            m.importBlendShapes = IsCharacter(assetPath);
            m.importCameras = false; m.importLights = false;
            m.useFileScale = true; m.globalScale = 1f;
        }

        /// <summary>Body bones only. The skeleton Unity already stored (pose) is left as it is.</summary>
        static void MapReducedBody(ModelImporter m)
        {
            var desc = m.humanDescription;
            var human = new HumanBone[ReducedBody.Length];
            for (int i = 0; i < ReducedBody.Length; i++)
            {
                human[i] = new HumanBone
                {
                    humanName = ReducedBody[i].human,
                    boneName = ReducedBody[i].bone,
                    limit = new HumanLimit { useDefaultValues = true },
                };
            }
            desc.human = human;
            m.humanDescription = desc;
        }

        void OnPreprocessAnimation()
        {
            if (!(assetImporter is ModelImporter m) || !IsClips(assetPath)) return;
            var clips = m.defaultClipAnimations.Select(c =>
            {
                c.name = ClipName(c.takeName);
                c.loopTime = c.name.Contains("Loop");
                c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true; // in place: the controller moves the body
                c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
                return c;
            }).ToArray();
            m.clipAnimations = clips;
        }

        /// <summary>What shines on a car (tools/cars/finish_car.py): numbers, not a color.</summary>
        static bool CarGloss(string path) => path.StartsWith("Assets/Art/Textures/Cars/V2/") && path.EndsWith("_gloss.png");

        void OnPreprocessTexture()
        {
            if (!(assetImporter is TextureImporter t)) return;
            if (assetPath.StartsWith("Assets/Art/UI/RolePortraits/") && assetPath.EndsWith(".png"))
            {
                PortraitTexture(t);
                return;
            }
            bool art = assetPath.StartsWith("Assets/Art/Models/") || assetPath.StartsWith("Assets/Art/Textures/");
            if (!art) return;
            bool normal = assetPath.Contains("_normal");
            // data maps hold numbers, not colors: URP metallic (R) and smoothness (A), or a roughness or occlusion map
            bool data = assetPath.Contains("_metalsmooth") || assetPath.Contains("_roughness") || assetPath.Contains("_occlusion") || CarGloss(assetPath);
            // v73 rule: normal and roughness (metalsmooth) maps import with sRGB off, every color map
            // (base color, emission) with sRGB on. A normal map type is always sampled linear.
            if (normal) { t.textureType = TextureImporterType.NormalMap; t.sRGBTexture = false; }
            else if (data) { t.textureType = TextureImporterType.Default; t.sRGBTexture = false; t.alphaSource = TextureImporterAlphaSource.FromInput; }
            else t.sRGBTexture = true;
            // hero props seen up close keep 2048 px color (tools/extract_prop_textures.mjs names them _2k); the
            // other prop maps are sized by how close they get seen (Size), which keeps the APK down
            bool prop = assetPath.StartsWith("Assets/Art/Textures/Props/");
            bool hero = assetPath.Contains("_2k_");
            // v74 buildings: the clean wall color at 2048 (spec A.5 caps every building map at 2048), its normal
            // and the roughness maps at 1024, the Meshy trim atlas (Material_0) at its own 1024
            // v75g: the white house walls keep their normal and roughness at 2048 too (its stucco lives in the normal map); v75h: Matthew's v3 house-02, apt-mixed-use and barber too
            bool building = assetPath.StartsWith("Assets/Art/Textures/Buildings/");
            int max = prop ? Size(assetPath, normal, data, hero) : building ? (assetPath.Contains("__walls_basecolor") || assetPath.EndsWith("store-bodega__Material_0_basecolor.jpg") || assetPath.EndsWith("store-pawn__Material_0_basecolor.jpg") /* most of their front brick is there */ || (assetPath.Contains("__walls_") && (assetPath.Contains("house-01-bungalow") || assetPath.Contains("house-02-two-story") || assetPath.Contains("apt-mixed-use") || assetPath.Contains("store-barber"))) ? 2048 : 1024) : hero ? 2048 : 1024;
            if (assetPath.StartsWith("Assets/Art/Textures/Cars/V2/") && assetPath.Contains("_body")) max = 2048;   // every face has its own place since tools/cars/finish_car.py
            if (assetPath.StartsWith("Assets/Art/Models/Characters/Player/player_")) max = 2048;   // his body and his head side by side on one 2048 x 1024 sheet (tools/player_head_swap.py)
            t.mipmapEnabled = true; t.maxTextureSize = max;
            // ground textures tile across big boxes and are seen at grazing angles
            if (assetPath.StartsWith("Assets/Art/Textures/Ground/")) { t.wrapMode = UnityEngine.TextureWrapMode.Repeat; t.anisoLevel = 8; t.filterMode = UnityEngine.FilterMode.Trilinear; }
            // near cars and street props sit at grazing angles on a phone; 8x is the Ultra ceiling, High and Low clamp at run time
            if (assetPath.StartsWith("Assets/Art/Textures/Cars/")) { t.anisoLevel = 8; t.filterMode = UnityEngine.FilterMode.Trilinear; }
            if (assetPath.StartsWith("Assets/Art/Textures/Props/") && !assetPath.Contains("Props/edge-")) { t.anisoLevel = 8; t.filterMode = UnityEngine.FilterMode.Trilinear; }
            // v75u car lettering: a cut-out panel over the doors. Clamped so the words do not repeat past the panel's
            // edge, and its alpha kept in the mips so the letters do not thin out with distance.
            if (assetPath.StartsWith("Assets/Art/Textures/Cars/V2/") && assetPath.EndsWith("_decal.png"))
            { t.wrapMode = UnityEngine.TextureWrapMode.Clamp; t.alphaIsTransparency = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.5f; t.filterMode = UnityEngine.FilterMode.Trilinear; t.anisoLevel = 8; }
            if (assetPath.EndsWith("yard_variation.png") || assetPath.EndsWith("ground_variation.png") || assetPath.EndsWith("wall_detail.png")) t.sRGBTexture = false;   // URP detail albedo: linear, 0.5 is neutral
            if (assetPath.StartsWith("Assets/Art/Textures/Props/") && assetPath.Contains("chainlink")) t.wrapMode = UnityEngine.TextureWrapMode.Repeat;
            // building walls are seen at grazing angles down the street: 8x anisotropic so the mips do not shimmer
            // v75 far towers: their window grid and lit window map tile and read in the fog
            if (assetPath.Contains("Props/edge-")) { t.wrapMode = UnityEngine.TextureWrapMode.Repeat; t.anisoLevel = 4; }
            if (building) { t.anisoLevel = 8; t.filterMode = UnityEngine.FilterMode.Trilinear; }   // spec E.2: mipmaps on, 8x anisotropic
            // character color, seen at 3.2 m: 4x anisotropic on the few 1024 maps, not on the whole town
            if (assetPath.Contains("/Characters/") && !normal && !data) { t.anisoLevel = 4; t.filterMode = UnityEngine.FilterMode.Trilinear; }
            // palm fronds are alpha tested: keep their coverage in the mips so the crowns do not thin out with
            // distance, and keep the alpha channel on WebGL (DXT5, not DXT1)
            // every alpha tested map (palm fronds, dry plants, the chain link wire, decals): keep the coverage in the
            // mips so they do not thin or stripe with distance, trilinear with 4x anisotropic, and the alpha kept on
            // WebGL (DXT5, not DXT1) and on Android in 4x4 ASTC blocks (8x8 blocks smear the cut edge into stripes)
            bool frond = assetPath.StartsWith("Assets/Art/Textures/Props/") && !normal && !data && (assetPath.Contains("palm_frond") || assetPath.Contains("dry_blades") || assetPath.Contains("decal-set") || assetPath.Contains("fence_wire") || assetPath.Contains("fx_dust"));
            // v75u: the car lettering panels are cut out too (4x4 ASTC on Android, DXT5 on WebGL so the alpha survives)
            frond |= assetPath.StartsWith("Assets/Art/Textures/Cars/V2/") && assetPath.EndsWith("_decal.png");
            if (frond) { t.alphaIsTransparency = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.5f; t.filterMode = UnityEngine.FilterMode.Trilinear; t.anisoLevel = 8; }
            t.textureCompression = TextureImporterCompression.Compressed;
            // M5: compressed on the GPU, not RGBA32. Android ASTC (6x6 color, 5x5 normals), WebGL DXT
            // (DXT1 color, DXT5 normals), which desktop browsers decode in hardware.
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = max,
                // props: 8x8 blocks (2 bits a pixel), except hero maps, cutout wire and the lettered signs (6x6)
                format = frond ? TextureImporterFormat.ASTC_4x4
                    : !prop ? (normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6)
                    : (hero && !data) || Crisp(assetPath) || assetPath.Contains("Props/edge-sky__") ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_8x8,
                compressionQuality = 50,
            });
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL", overridden = true, maxTextureSize = max,
                format = normal || data || frond ? TextureImporterFormat.DXT5 : TextureImporterFormat.DXT1,
                compressionQuality = 50,
            });
        }

        /// <summary>Roster cards: 1024, no mipmaps. Android uses 4x4 blocks so the faces stay sharp. Uncompressed would swell the APK.</summary>
        static void PortraitTexture(TextureImporter t)
        {
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.sRGBTexture = true;
            t.mipmapEnabled = false;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.alphaIsTransparency = false;
            t.npotScale = TextureImporterNPOTScale.None;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.anisoLevel = 1;
            t.maxTextureSize = 1024;
            t.textureCompression = TextureImporterCompression.Compressed;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 1024,
                format = TextureImporterFormat.ASTC_4x4, compressionQuality = 100,
            });
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL", overridden = true, maxTextureSize = 1024,
                format = TextureImporterFormat.DXT5, compressionQuality = 100,
            });
        }

        static readonly string[] SmallProps = { "tyre", "trashbag", "cardboard-box", "crate", "barrel", "manhole", "security-light",
            "newspaper-box", "mailbox", "utility-box-1", "utility-box-2", "aircon", "bus-stop-sign", "sign-post" };

        static bool Crisp(string path) => path.Contains("chainlink-panel__modular_chainlink_fence_wire") || path.Contains("decal-set") || path.Contains("street-blade") || path.Contains("stop-sign__stop") || path.Contains("pawn-sign") || path.Contains("liquor-sign") || path.Contains("laundromat-sign") || path.Contains("takeout-sign") || path.Contains("check-cashing-sign") || path.Contains("barber-sign") || path.Contains("auto-sign") || path.Contains("gas-store-sign") || path.Contains("gas-price-sign");

        /// <summary>Prop texture sizes: hero color 2048 with 1024 normals, glass 256, metal and smoothness 512,
        /// small clutter 512, the rest 1024 color and 512 normals.</summary>
        static int Size(string path, bool normal, bool data, bool hero)
        {
            var file = System.IO.Path.GetFileName(path);
            // skyline glass is seen across the haze: keep the kit's 1024, not the 256 used for near car glass
            if (file.StartsWith("edge-sky__")) return 1024;
            if (file.Contains("glass")) return 256;
            if (data) return 512;
            if (hero) return normal ? 1024 : 2048;
            if (normal) return 512;
            foreach (var p in SmallProps) if (file.StartsWith(p + "__")) return 512;
            return 1024;
        }

        /// <summary>Blender takes come out as "Armature|Idle_Loop_Armature"; keep "Idle_Loop".</summary>
        public static string ClipName(string take)
        {
            var n = take.Contains("|") ? take.Substring(take.LastIndexOf('|') + 1) : take;
            return n.EndsWith("_Armature") ? n.Substring(0, n.Length - "_Armature".Length) : n;
        }
    }
}
