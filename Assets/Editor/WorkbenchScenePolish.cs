using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Idempotently enhances Main.unity with Quest-friendly workbench lighting,
    /// subtle ACES post-processing (sub-asset persisted), ghost Fresnel material,
    /// a centered 4x3 numbered magnetic parts tray, and under-table drop recovery.
    /// </summary>
    public static class WorkbenchScenePolish
    {
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";
        private const string PostProfilePath = "Assets/_My Files/Materials/WorkbenchVolumeProfile.asset";
        private const string GhostShaderName = "WeaponSimulator/GhostFresnel";
        private const string GhostMatPath = "Assets/_My Files/Materials/M_Ghost.mat";
        private const string TrayMatPath = "Assets/_My Files/Materials/M_MagneticTray.mat";
        private const string TrayGridTexPath = "Assets/_My Files/Materials/TrayGrid.png";

        /// <summary>
        /// Verified autopsy_table top surface Y from Main.unity
        /// (bounds X=[-2.459, 0.615], Z=[0.223, 1.423], maxY=1.144).
        /// </summary>
        public const float AutopsyTableTopY = 1.144f;

        /// <summary>
        /// Safe weapon pivot Y so AR_C (lowest offset -0.171m) clears autopsy_table top (1.144m)
        /// by 5mm (minY = 1.149m, maxY = 1.518m).
        /// </summary>
        public const float RecommendedWeaponTableY = 1.32f;

        /// <summary>
        /// Safe weapon spawn position verified against autopsy_table and WorkbenchPartsTray:
        /// AR_C relative X=[-0.390, +0.668] -> world X=[-0.490, +0.568] (0.150m right of tray edge
        /// -0.640, 0.047m inside table +X edge 0.615), Y=[1.149, 1.518], Z=[0.757, 0.861].
        /// </summary>
        public static readonly Vector3 RecommendedWeaponSpawnPos = new Vector3(-0.10f, RecommendedWeaponTableY, 0.80f);

        private const int TrayColumns = 4;
        private const int TrayRows = 3;
        private const float TraySpacingX = 0.21f;
        private const float TraySpacingZ = 0.16f;
        private static readonly Vector3 TrayWorldPos = new Vector3(-1.12f, 1.150f, 0.80f);
        private static readonly Vector3 TrayMatLocalPos = new Vector3(0f, -0.005f, 0f);
        private static readonly Vector3 TrayMatScale = new Vector3(0.96f, 0.01f, 0.60f);

        [MenuItem("Tools/Weapon Simulator/Setup Workbench Scene & Polish")]
        public static void SetupScene()
        {
            if (EditorSceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            EnsureGhostMaterial();
            EnsureWorkbenchLight();
            EnsureGlobalVolume();
            var tray = EnsurePartsTray();
            EnsureDropRecovery(tray.transform);

            var hud = Object.FindAnyObjectByType<VRWeaponSimulator.UI.WorkbenchHUD>();
            if (hud != null)
            {
                hud.partsTray = tray;
                EditorUtility.SetDirty(hud);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[WorkbenchScenePolish] Workbench lighting, URP volume, ghost material, 4x3 magnetic tray, and drop recovery configured in Main.unity.");
        }

        [MenuItem("Tools/Weapon Simulator/Regenerate Ghost Material & Tray Texture")]
        public static void RegenerateVisualAssets()
        {
            EnsureGhostMaterial();
            EnsureTrayGridTexture(forceRegenerate: true);
            EnsureMagneticTrayMaterial();
            AssetDatabase.SaveAssets();
            Debug.Log("[WorkbenchScenePolish] Regenerated M_Ghost.mat, TrayGrid.png, and M_MagneticTray.mat.");
        }

        public static Material EnsureGhostMaterial()
        {
            var shader = Shader.Find(GhostShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[WorkbenchScenePolish] Shader '{GhostShaderName}' not found.");
                return AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_Ghost" };
                AssetDatabase.CreateAsset(mat, GhostMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            var baseColor = new Color(0.0f, 0.9f, 1.0f, 0.35f);
            var rimColor = new Color(0.65f, 1.0f, 1.0f, 1.0f);

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetColor("_RimColor", rimColor);
            mat.SetFloat("_RimPower", 2.2f);
            mat.SetFloat("_BaseAlpha", 0.35f);
            mat.SetFloat("_PulseSpeed", 2.5f);
            mat.SetFloat("_PulseMin", 0.65f);
            mat.SetFloat("_PulseMax", 1.0f);
            mat.enableInstancing = true;
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureWorkbenchLight()
        {
            const string lightName = "WorkbenchKeyLight";
            var go = GameObject.Find(lightName);
            if (go == null)
            {
                go = new GameObject(lightName);
                Undo.RegisterCreatedObjectUndo(go, "Create Workbench Key Light");
            }

            go.transform.position = new Vector3(0.0f, 2.35f, 0.65f);
            go.transform.LookAt(new Vector3(0.0f, 1.24f, 0.80f));

            var light = go.GetComponent<Light>();
            if (light == null) light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(0.95f, 0.97f, 1.0f);
            light.intensity = 7.0f;
            light.range = 5.5f;
            light.spotAngle = 86f;
            light.innerSpotAngle = 54f;
            light.shadows = LightShadows.None;
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(light);

            // Soft shadowless fill centered over the magnetic parts tray
            const string trayLightName = "WorkbenchTrayFillLight";
            var trayLightGo = GameObject.Find(trayLightName);
            if (trayLightGo == null)
            {
                trayLightGo = new GameObject(trayLightName);
                Undo.RegisterCreatedObjectUndo(trayLightGo, "Create Workbench Tray Fill Light");
            }

            trayLightGo.transform.position = new Vector3(TrayWorldPos.x, 2.30f, 0.72f);
            trayLightGo.transform.LookAt(TrayWorldPos);

            var trayLight = trayLightGo.GetComponent<Light>();
            if (trayLight == null) trayLight = trayLightGo.AddComponent<Light>();
            trayLight.type = LightType.Spot;
            trayLight.color = new Color(0.90f, 0.96f, 1.0f);
            trayLight.intensity = 4.2f;
            trayLight.range = 3.5f;
            trayLight.spotAngle = 68f;
            trayLight.innerSpotAngle = 40f;
            trayLight.shadows = LightShadows.None;
            EditorUtility.SetDirty(trayLightGo);
            EditorUtility.SetDirty(trayLight);
        }

        private static void EnsureGlobalVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }

            // Remove any broken null component references serialized previously
            if (profile.components != null)
            {
                int removed = profile.components.RemoveAll(c => c == null);
                if (removed > 0)
                    Debug.Log($"[WorkbenchScenePolish] Removed {removed} null component(s) from WorkbenchVolumeProfile.");
            }

            if (!profile.TryGet<Tonemapping>(out var tm) || tm == null)
                tm = profile.Add<Tonemapping>(true);
            tm.name = nameof(Tonemapping);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);
            PersistSubAsset(tm, profile);

            if (!profile.TryGet<Bloom>(out var bloom) || bloom == null)
                bloom = profile.Add<Bloom>(true);
            bloom.name = nameof(Bloom);
            bloom.active = true;
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.55f);
            bloom.highQualityFiltering.Override(false); // Quest-friendly
            PersistSubAsset(bloom, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            const string volName = "WorkbenchPostProcessVolume";
            var go = GameObject.Find(volName);
            if (go == null)
            {
                go = new GameObject(volName);
                Undo.RegisterCreatedObjectUndo(go, "Create Workbench Volume");
            }

            var vol = go.GetComponent<Volume>();
            if (vol == null) vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(vol);
        }

        private static void PersistSubAsset(VolumeComponent component, VolumeProfile profile)
        {
            if (component == null || profile == null) return;
            if (!AssetDatabase.Contains(component))
                AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(component);
        }

        private static WeaponPartsTray EnsurePartsTray()
        {
            const string trayName = "WorkbenchPartsTray";
            var go = GameObject.Find(trayName);
            if (go == null)
            {
                go = new GameObject(trayName);
                Undo.RegisterCreatedObjectUndo(go, "Create Workbench Parts Tray");
            }

            go.transform.SetPositionAndRotation(TrayWorldPos, Quaternion.identity);

            var tray = go.GetComponent<WeaponPartsTray>();
            if (tray == null) tray = go.AddComponent<WeaponPartsTray>();
            tray.columns = TrayColumns;
            tray.spacingX = TraySpacingX;
            tray.spacingZ = TraySpacingZ;
            tray.surfaceHeightOffset = 0.008f;
            EditorUtility.SetDirty(tray);

            Transform matChild = go.transform.Find("MagneticTrayMat");
            GameObject matGo;
            if (matChild == null)
            {
                matGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                matGo.name = "MagneticTrayMat";
                matGo.transform.SetParent(go.transform, false);
                Undo.RegisterCreatedObjectUndo(matGo, "Create Magnetic Tray Mat");
            }
            else
            {
                matGo = matChild.gameObject;
            }

            matGo.transform.localPosition = TrayMatLocalPos;
            matGo.transform.localRotation = Quaternion.identity;
            matGo.transform.localScale = TrayMatScale;

            var col = matGo.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            EnsureTrayGridTexture(forceRegenerate: false);
            var mat = EnsureMagneticTrayMaterial();
            var mr = matGo.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                EditorUtility.SetDirty(mr);
            }

            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(matGo);
            return tray;
        }

        public static Texture2D EnsureTrayGridTexture(bool forceRegenerate)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(TrayGridTexPath);
            if (existing != null && !forceRegenerate)
            {
                ConfigureTrayTextureImporter(TrayGridTexPath);
                return existing;
            }

            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);

            Color baseDark = new Color32(24, 29, 38, 255);
            Color bayBg = new Color32(31, 38, 50, 255);
            Color frameBorder = new Color32(62, 78, 98, 255);
            Color bayBorder = new Color32(72, 92, 116, 255);
            Color accentCyan = new Color32(48, 196, 224, 255);
            Color labelColor = new Color32(150, 214, 232, 255);

            var pixels = new Color[size * size];

            // Brushed gunmetal background
            for (int y = 0; y < size; y++)
            {
                float stripe = ((y * 37) % 11) * 0.0025f;
                for (int x = 0; x < size; x++)
                {
                    float fine = (((x * 13 + y * 5) % 17) - 8) * 0.0008f;
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(baseDark.r + stripe + fine),
                        Mathf.Clamp01(baseDark.g + stripe + fine),
                        Mathf.Clamp01(baseDark.b + stripe + fine),
                        1f);
                }
            }

            // Outer frame border
            DrawRectOutline(pixels, size, 8, 8, size - 16, size - 16, 3, frameBorder);
            DrawCornerBrackets(pixels, size, 16, 16, size - 32, size - 32, 22, 3, accentCyan);

            // 4x3 cells aligned with centered TraySpacingX / TraySpacingZ over TrayMatScale (0.96 x 0.60)
            float cellW = (TraySpacingX / TrayMatScale.x) * size;
            float cellH = (TraySpacingZ / TrayMatScale.z) * size;
            float padX = cellW * 0.06f;
            float padY = cellH * 0.07f;

            for (int row = 0; row < TrayRows; row++)
            {
                float centerV = 0.5f + ((TrayRows - 1) * 0.5f - row) * (TraySpacingZ / TrayMatScale.z);
                int cy = Mathf.RoundToInt(centerV * size);

                for (int col = 0; col < TrayColumns; col++)
                {
                    float centerU = 0.5f + (col - (TrayColumns - 1) * 0.5f) * (TraySpacingX / TrayMatScale.x);
                    int cx = Mathf.RoundToInt(centerU * size);

                    int rx = Mathf.RoundToInt(cx - cellW * 0.5f + padX);
                    int ry = Mathf.RoundToInt(cy - cellH * 0.5f + padY);
                    int rw = Mathf.RoundToInt(cellW - padX * 2f);
                    int rh = Mathf.RoundToInt(cellH - padY * 2f);

                    FillRect(pixels, size, rx, ry, rw, rh, bayBg);
                    DrawRectOutline(pixels, size, rx, ry, rw, rh, 2, bayBorder);
                    DrawCornerBrackets(pixels, size, rx + 2, ry + 2, rw - 4, rh - 4, 12, 2, accentCyan);

                    // Subtle center crosshair
                    FillRect(pixels, size, cx - 5, cy - 1, 11, 2, frameBorder);
                    FillRect(pixels, size, cx - 1, cy - 5, 2, 11, frameBorder);

                    int slotNumber = row * TrayColumns + col + 1;
                    string label = slotNumber < 10 ? "0" + slotNumber : slotNumber.ToString();
                    DrawDigits(pixels, size, label, rx + 8, ry + rh - 22, 2, labelColor);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            string fullPath = Path.GetFullPath(TrayGridTexPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(TrayGridTexPath, ImportAssetOptions.ForceUpdate);
            ConfigureTrayTextureImporter(TrayGridTexPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TrayGridTexPath);
        }

        private static void ConfigureTrayTextureImporter(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
            if (importer.anisoLevel != 4) { importer.anisoLevel = 4; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.maxTextureSize != 512) { importer.maxTextureSize = 512; changed = true; }

            var android = importer.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != 512 || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.overridden = true;
                android.maxTextureSize = 512;
                android.format = TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(android);
                changed = true;
            }

            if (changed) importer.SaveAndReimport();
        }

        private static Material EnsureMagneticTrayMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(TrayMatPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null) return null;
                mat = new Material(shader) { name = "M_MagneticTray" };
                AssetDatabase.CreateAsset(mat, TrayMatPath);
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TrayGridTexPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.25f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.38f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDropRecovery(Transform recoveryAnchor)
        {
            const string recName = "WorkbenchDropRecovery";
            var go = GameObject.Find(recName);
            if (go == null)
            {
                go = new GameObject(recName);
                Undo.RegisterCreatedObjectUndo(go, "Create Drop Recovery Volume");
            }

            go.transform.position = new Vector3(0f, 0.05f, 0.80f);

            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(12f, 0.4f, 12f); // Y = [-0.15, 0.25]

            var rec = go.GetComponent<WeaponDropRecovery>();
            if (rec == null) rec = go.AddComponent<WeaponDropRecovery>();
            rec.recoveryAnchor = recoveryAnchor;
            rec.fallbackPosition = RecommendedWeaponSpawnPos;
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(box);
            EditorUtility.SetDirty(rec);
        }

        private static void FillRect(Color[] pixels, int size, int x0, int y0, int w, int h, Color c)
        {
            int xMax = Mathf.Min(size, x0 + w);
            int yMax = Mathf.Min(size, y0 + h);
            for (int y = Mathf.Max(0, y0); y < yMax; y++)
                for (int x = Mathf.Max(0, x0); x < xMax; x++)
                    pixels[y * size + x] = c;
        }

        private static void DrawRectOutline(Color[] pixels, int size, int x0, int y0, int w, int h, int t, Color c)
        {
            FillRect(pixels, size, x0, y0, w, t, c);
            FillRect(pixels, size, x0, y0 + h - t, w, t, c);
            FillRect(pixels, size, x0, y0, t, h, c);
            FillRect(pixels, size, x0 + w - t, y0, t, h, c);
        }

        private static void DrawCornerBrackets(Color[] pixels, int size, int x0, int y0, int w, int h, int len, int t, Color c)
        {
            FillRect(pixels, size, x0, y0, len, t, c);
            FillRect(pixels, size, x0, y0, t, len, c);

            FillRect(pixels, size, x0 + w - len, y0, len, t, c);
            FillRect(pixels, size, x0 + w - t, y0, t, len, c);

            FillRect(pixels, size, x0, y0 + h - t, len, t, c);
            FillRect(pixels, size, x0, y0 + h - len, t, len, c);

            FillRect(pixels, size, x0 + w - len, y0 + h - t, len, t, c);
            FillRect(pixels, size, x0 + w - t, y0 + h - len, t, len, c);
        }

        private static readonly byte[][] DigitFont5x7 =
        {
            new byte[] { 0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110 }, // 0
            new byte[] { 0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110 }, // 1
            new byte[] { 0b01110, 0b10001, 0b00001, 0b00110, 0b01000, 0b10000, 0b11111 }, // 2
            new byte[] { 0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110 }, // 3
            new byte[] { 0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010 }, // 4
            new byte[] { 0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110 }, // 5
            new byte[] { 0b00110, 0b01000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110 }, // 6
            new byte[] { 0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000 }, // 7
            new byte[] { 0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110 }, // 8
            new byte[] { 0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00010, 0b01100 }, // 9
        };

        private static void DrawDigits(Color[] pixels, int size, string text, int x0, int y0, int scale, Color c)
        {
            int cursorX = x0;
            for (int i = 0; i < text.Length; i++)
            {
                int d = text[i] - '0';
                if (d < 0 || d > 9) continue;
                var glyph = DigitFont5x7[d];
                for (int gy = 0; gy < 7; gy++)
                {
                    byte rowBits = glyph[gy];
                    for (int gx = 0; gx < 5; gx++)
                    {
                        if ((rowBits & (1 << (4 - gx))) != 0)
                            FillRect(pixels, size, cursorX + gx * scale, y0 + (6 - gy) * scale, scale, scale, c);
                    }
                }
                cursorX += 6 * scale;
            }
        }
    }
}
