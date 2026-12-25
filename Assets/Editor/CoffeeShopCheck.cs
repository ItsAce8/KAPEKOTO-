using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Editor-only checks. The Windows player never includes this class.
public static class CoffeeShopCheck
{
    const string ScenePath = "Assets/Scenes/CoffeeShop.unity";
    const string TestKey = "KAPEKOTO.CheckPlayMode";
    const BuildTarget Windows = BuildTarget.StandaloneWindows64;

    // Run once from Unity's command line. Never replace an existing scene.
    public static void CreateScene()
    {
        if (File.Exists(ScenePath)) throw new InvalidOperationException(ScenePath);
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
            "Assets/Settings/PC_RPAsset.asset");
        if (!pipeline) throw new InvalidOperationException("Missing URP asset");
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        QualitySettings.vSyncCount = 1;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(Windows, false);
        PlayerSettings.SetGraphicsAPIs(Windows, new[] { GraphicsDeviceType.Direct3D11 });
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.kapekoto.game");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(-1.62f, 1.65f, -3.45f);
        camera.transform.rotation = Quaternion.Euler(3.44f, 16.62f, 0);
        camera.fieldOfView = 68;
        camera.nearClipPlane = 0.045f;
        camera.farClipPlane = 32;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(38, 25, 19, 255);
        camera.allowHDR = false;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        sun.color = new Color32(255, 211, 161, 255);
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.None;
        sun.GetUniversalAdditionalLightData();
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color32(171, 143, 122, 255);
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("KAPEKOTO scene saved");
    }

    public static void Play()
    {
        // Let the Editor finish its startup callbacks before the domain reload.
        EditorApplication.delayCall += () =>
        {
            EditorSceneManager.OpenScene(ScenePath);
            SessionState.SetBool(TestKey, true);
            EditorApplication.EnterPlaymode();
        };
    }

    // SessionState survives the script reload when Unity enters Play Mode.
    [InitializeOnEnterPlayMode]
    static void StartCheck(EnterPlayModeOptions options)
    {
        if (SessionState.GetBool(TestKey, false)) EditorApplication.update += CheckFrame;
    }

    static void CheckFrame()
    {
        if (!EditorApplication.isPlaying || Time.frameCount < 5) return;
        EditorApplication.update -= CheckFrame;
        SessionState.EraseBool(TestKey);
        var scene = SceneManager.GetActiveScene();
        // Batch mode has no visible Game view. Request one real camera render.
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        camera.targetTexture = target;
        camera.Render();
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        Debug.Log($"Scene={scene.path}, camera={camera}, sun={RenderSettings.sun}, " +
            $"pipeline={RenderPipelineManager.currentPipeline}, API={SystemInfo.graphicsDeviceType}, " +
            $"backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)}");
        bool valid = scene.path == ScenePath && Camera.main && RenderSettings.sun
            && RenderPipelineManager.currentPipeline is UniversalRenderPipeline
            && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11
            && BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, Windows)
            && PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) == ScriptingImplementation.Mono2x;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var component in root.GetComponentsInChildren<Component>(true))
                valid &= component != null;
        Debug.Log($"QA render draws={UnityStats.drawCalls} triangles={UnityStats.triangles} vertices={UnityStats.vertices}");
        valid &= ShopRoutes.Verify();
        valid &= PlayerChecks.Verify();
        try { CoffeeChecks.Verify(); OrderChecks.Verify(); ShiftChecks.Verify(); InterfaceChecks.CheckLargeScreens(); }
        catch (Exception error) { Debug.LogException(error); valid = false; }
        Debug.Log($"KAPEKOTO Play Mode valid={valid}, frames={Time.frameCount}, " +
            $"devices={InputSystem.devices.Count}, UI={typeof(UnityEngine.UI.CanvasScaler)}, TMP={typeof(TMPro.TMP_Text)}");
        EditorApplication.Exit(valid ? 0 : 1);
    }

    [MenuItem("KAPEKOTO/Build Windows Production")]
    public static void BuildProduction()
    {
        var target=NamedBuildTarget.Standalone;
        if(PlayerSettings.GetScriptingDefineSymbols(target).Length!=0 ||
            PlayerSettings.GetScriptingBackend(target)!=ScriptingImplementation.Mono2x ||
            PlayerSettings.GetGraphicsAPIs(Windows)[0]!=GraphicsDeviceType.Direct3D11)
            throw new InvalidOperationException("Check standalone symbols, Mono and Direct3D 11 before release.");

        Debug.Log($"Production {PlayerSettings.bundleVersion} stripping={PlayerSettings.GetManagedStrippingLevel(target)}");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Windows/KAPEKOTO!.exe",
            target = Windows,
            options = BuildOptions.StrictMode | BuildOptions.CompressWithLz4HC
        });
        Debug.Log($"Production {report.summary.result} options={report.summary.options} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings}");
        if(report.summary.result!=BuildResult.Succeeded) throw new InvalidOperationException("Production build failed");
    }

    public static void BuildSmoke()
    {
        foreach(string path in AssetDatabase.FindAssets("t:Material",new[]{"Assets"}))
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(path));
            if(!material || !material.shader || !material.shader.isSupported)
                throw new InvalidOperationException("Invalid material "+AssetDatabase.GUIDToAssetPath(path));
        }
        foreach(string id in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}))
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));
            foreach(var component in prefab.GetComponentsInChildren<Component>(true))
                if(!component) throw new InvalidOperationException("Missing script on "+prefab.name);
        }
        var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KapeCup.png");
        if(!icon) throw new InvalidOperationException("Missing cup icon");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown,new[]{icon},IconKind.Application);
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/QA/KAPEKOTO!.exe",
            target = Windows,
            options = BuildOptions.StrictMode,
            extraScriptingDefines = new[] { "PLAYER_CHECK", "SHOP_CHECK" }
        });
        Debug.Log($"KAPEKOTO smoke build {result.summary.result}, errors={result.summary.totalErrors}");
        if (result.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Build failed");
    }
}
