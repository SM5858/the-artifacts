using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheArtifacts.Mobile.Editor
{
    /// <summary>
    /// The mobile check-in's scene and its iOS build. The scene holds a camera and the app (everything is drawn in
    /// code); the build makes an Xcode project of that one scene, which is opened in Xcode, signed with a team, and
    /// run on a phone. The PC build's scene list is left as it is.
    /// </summary>
    public static class MobileBuildMenu
    {
        public const string ScenePath = "Assets/_Project/Mobile/Scenes/CheckIn.unity";
        const string ArtPath = "Assets/_Project/Art/SandboxArt.asset";
        static readonly string[] Shaders =
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit",
            "Skybox/Procedural", "Sprites/Default",
        };
        const string WhyLocation = "The Artifacts checks that you are at a landmark before it opens that landmark's dungeon.";

        [MenuItem("The Artifacts/Mobile/Create Check-in Scene")]
        public static void CreateScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraGo = new GameObject("Camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.065f, 0.1f);
            camera.cullingMask = 0;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.tag = "MainCamera";
            new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;
            var app = new GameObject("Check-in").AddComponent<CheckInApp>();
            var so = new SerializedObject(app);
            // The PC game's models (her, the Guardians as statues), when the project has them.
            var art = AssetDatabase.LoadMainAssetAtPath(ArtPath);
            if (art != null) so.FindProperty("art").objectReferenceValue = art;
            // The shaders the code asks for by name, so the build carries them.
            var shaders = so.FindProperty("shaders");
            shaders.arraySize = 0;
            foreach (var name in Shaders)
            {
                var shader = Shader.Find(name);
                if (shader == null) { Debug.LogWarning($"Check-in scene: no shader named {name}"); continue; }
                shaders.InsertArrayElementAtIndex(shaders.arraySize);
                shaders.GetArrayElementAtIndex(shaders.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Check-in scene saved: {ScenePath}");
        }

        [MenuItem("The Artifacts/Mobile/Build iOS Check-in (Xcode project)")]
        public static void BuildIos()
        {
            CreateScene();
            PlayerSettings.iOS.locationUsageDescription = WhyLocation;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            // The notices of landmarks near by are told by place: the phone's location framework goes into the build,
            // and the player is asked about notices after signing in, not the moment the app opens.
            Unity.Notifications.NotificationSettings.iOSSettings.UseLocationNotificationTrigger = true;
            Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
            // The template's identifier cannot be signed: one of our own, which Xcode's Signing page can still change.
            if (PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS).Contains("template"))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.theartifacts.checkin");
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "ios-checkin"));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.iOS,
                locationPathName = folder,
                // A development build keeps the "Test position" button, for trying the flow away from the campus.
                options = BuildOptions.Development,
            });
            Debug.Log($"iOS check-in build: {report.summary.result}, {report.summary.totalErrors} error(s); Xcode project in {folder}");
        }
    }
}
