using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the web demo for desktops and phones as one page. Everything is shared except the data file:
/// desktops load the original textures, phones load smaller ones in ASTC, the format that phone GPUs read directly.
/// Without ASTC a phone unpacks every texture to full size in memory, which is what crashed the first version.
/// </summary>
public static class WebBuild
{
    private const string DesktopPath = "Builds/Web";
    private const string PhonePath = "Builds/Phone";
    private const int PhoneMaxTextureSize = 1024;

    // Desktop uses BC7 and BC6H for these, which phones can't read. HDR has no ASTC format in WebGL, so highlights
    // above white are clipped on phones.
    private static readonly (string path, TextureImporterFormat format)[] PhoneSkyboxes =
    {
        ("Assets/2D/360Space.tif", TextureImporterFormat.ASTC_5x5),
        ("Assets/2D/mirrored_hall_4k.exr", TextureImporterFormat.ASTC_5x5),
    };

    // The demo takes every touch, so inside another site's page it would trap the finger of someone scrolling past.
    // A phone gets a picture there instead, which opens the demo on a page of its own.
    private const string PosterPath = "Assets/Editor/phone-poster.jpg";
    private const string PosterPageExtras = @"
        if (isPoster) {
          var posterStyle = document.createElement('style');
          posterStyle.textContent = `
            #phone-poster { position: fixed; inset: 0; z-index: 1; box-sizing: border-box; display: flex; flex-direction: column; align-items: center; justify-content: flex-end; gap: 16px; padding: 32px 24px; background: linear-gradient(transparent 45%, #000d 75%), url(TemplateData/phone-poster.jpg) center / cover #000; color: #fff; font: 16px/1.5 system-ui, sans-serif; text-align: center; text-decoration: none }
            #phone-poster b { padding: 14px 32px; background: #e6d27a; color: #000; font-size: 18px }`;
          document.head.appendChild(posterStyle);
          var poster = document.createElement('a');
          poster.id = 'phone-poster';
          poster.href = location.href;
          poster.target = '_top';
          poster.innerHTML = '<b>Play the demo</b><span>Hold the throttle to hear the engine. Drag to look around, pinch to zoom.</span>';
          document.body.appendChild(poster);
        }
";

    // Holding the throttle must not select text or open a menu. The fullscreen button only appears where the browser
    // can do it: Android and iPad, but not iPhone, where Safari keeps fullscreen for videos.
    private const string PhonePageExtras = @"
        if (!isPoster) {
          var style = document.createElement('style');
          style.textContent = `
            html, body { background: #000; overflow: hidden; touch-action: none; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none }
            #phone-fullscreen { position: fixed; top: 12px; right: 12px; width: 44px; height: 44px; border: 0; background: url(""data:image/svg+xml,%3Csvg xmlns=%27http://www.w3.org/2000/svg%27 viewBox=%270 0 24 24%27 fill=%27none%27 stroke=%27%23e6d27a%27 stroke-width=%272%27%3E%3Cpath d=%27M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5%27/%3E%3C/svg%3E"") no-repeat center / 28px }
            @media (orientation: landscape) { #phone-fullscreen { right: auto; left: 27% } }
            :fullscreen #phone-fullscreen { display: none }`;
          document.head.appendChild(style);
          if (document.fullscreenEnabled) {
            var fullscreenButton = document.createElement('button');
            fullscreenButton.id = 'phone-fullscreen';
            fullscreenButton.setAttribute('aria-label', 'Fullscreen');
            fullscreenButton.onclick = () => document.documentElement.requestFullscreen();
            document.querySelector('#unity-container').appendChild(fullscreenButton);
          }
        }
";

    private const string KeepSoundOn = @"
                // Phones pause sound when you switch apps, lock the screen or take a call. FMOD only turns it on
                // once, on the first touch, and Safari ignores that if the finger slid (WebKit bug 248265).
                for (const event of ['touchstart', 'touchend', 'pointerup', 'click', 'keydown']) window.addEventListener(event, () => {
                  const audio = unityInstance.Module.mContext || unityInstance.Module.context;
                  if (audio && audio.state !== 'running') audio.resume();
                });";

    /// <summary>GitHub Pages can't tell browsers that a file is Brotli, so the page unpacks the files itself.</summary>
    [MenuItem("Build/Web for GitHub Pages")]
    public static void GitHubPages() => Build(WebGLCompressionFormat.Brotli, true);

    /// <summary>Uncompressed, because browsers only accept Brotli over HTTPS and a local test server is plain HTTP.</summary>
    [MenuItem("Build/Web for local testing")]
    public static void LocalTest() => Build(WebGLCompressionFormat.Disabled);

    private static void Build(WebGLCompressionFormat compression, bool unpackInPage = false)
    {
        var originalCompression = PlayerSettings.WebGL.compressionFormat;
        bool originalFallback = PlayerSettings.WebGL.decompressionFallback;
        var originalSubtarget = EditorUserBuildSettings.webGLBuildSubtarget;
        int originalMaxSize = EditorUserBuildSettings.overrideMaxTextureSize;
        var originalSkyboxes = new List<(TextureImporter importer, TextureImporterPlatformSettings settings)>();

        try
        {
            PlayerSettings.WebGL.compressionFormat = compression;
            PlayerSettings.WebGL.decompressionFallback = unpackInPage;

            foreach (var (path, format) in PhoneSkyboxes)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                originalSkyboxes.Add((importer, importer.GetPlatformTextureSettings("WebGL")));
                var phone = importer.GetPlatformTextureSettings("WebGL");
                phone.overridden = true;
                phone.maxTextureSize = PhoneMaxTextureSize;
                phone.format = format;
                importer.SetPlatformTextureSettings(phone);
                importer.SaveAndReimport();
            }
            BuildVariant(PhonePath, WebGLTextureSubtarget.ASTC, PhoneMaxTextureSize);

            RestoreSkyboxes(originalSkyboxes);
            BuildVariant(DesktopPath, WebGLTextureSubtarget.DXT, 0);

            MergePhoneDataIntoDesktopBuild();
        }
        finally
        {
            RestoreSkyboxes(originalSkyboxes);
            PlayerSettings.WebGL.compressionFormat = originalCompression;
            PlayerSettings.WebGL.decompressionFallback = originalFallback;
            EditorUserBuildSettings.webGLBuildSubtarget = originalSubtarget;
            EditorUserBuildSettings.overrideMaxTextureSize = originalMaxSize;
        }
    }

    private static void RestoreSkyboxes(List<(TextureImporter importer, TextureImporterPlatformSettings settings)> skyboxes)
    {
        foreach (var (importer, settings) in skyboxes)
        {
            importer.SetPlatformTextureSettings(settings);
            importer.SaveAndReimport();
        }
        skyboxes.Clear();
    }

    private static void BuildVariant(string path, WebGLTextureSubtarget textures, int maxTextureSize)
    {
        EditorUserBuildSettings.webGLBuildSubtarget = textures;
        EditorUserBuildSettings.overrideMaxTextureSize = maxTextureSize; // 0 keeps each texture's own size.
        AssetDatabase.Refresh();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = path,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            subtarget = (int)textures,
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception($"{path} build {report.summary.result} with {report.summary.totalErrors} errors");
    }

    private static void MergePhoneDataIntoDesktopBuild()
    {
        string phoneCode = FindBuildFile(PhonePath, ".wasm");
        string desktopCode = FindBuildFile(DesktopPath, ".wasm");
        if (!File.ReadAllBytes(phoneCode).SequenceEqual(File.ReadAllBytes(desktopCode)))
            throw new Exception("The phone and desktop builds have different code, so they can't share a page.");

        string phoneData = FindBuildFile(PhonePath, ".data");
        string desktopData = Path.GetFileName(FindBuildFile(DesktopPath, ".data"));
        string phoneDataName = Path.GetFileName(phoneData);
        string desktopBuild = Path.Combine(DesktopPath, "Build");
        // Unity leaves files it doesn't know in place, so an earlier build's phone data could end up in the upload.
        foreach (string old in Directory.GetFiles(desktopBuild, Path.GetFileName(PhonePath) + ".*")) File.Delete(old);
        File.Copy(phoneData, Path.Combine(desktopBuild, phoneDataName));

        // Unity's default page already fills the screen on phones. It only needs to pick the right data file.
        string pagePath = Path.Combine(DesktopPath, "index.html");
        string page = File.ReadAllText(pagePath);
        const string phoneTest = "/iPhone|iPad|iPod|Android/i.test(navigator.userAgent)";
        page = ReplaceOnce(page, $"if ({phoneTest}) {{",
            "if (isHandheld) {\n        // Three pixels per point costs memory and speed with no visible gain here.\n" +
            "        config.devicePixelRatio = Math.min(window.devicePixelRatio, 2);\n\n" +
            "        // Without this, an iPhone in silent mode mutes the demo.\n" +
            "        if (navigator.audioSession) navigator.audioSession.type = 'playback';\n");
        page = ReplaceOnce(page, "var buildUrl = \"Build\";",
            "var buildUrl = \"Build\";\n      // iPads identify as Macs, but Macs have no touch screen.\n" +
            $"      var isHandheld = {phoneTest} || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);\n" +
            "      var isPoster = isHandheld && window.self !== window.top;");
        page = ReplaceOnce(page, $"buildUrl + \"/{desktopData}\"",
            $"buildUrl + (isHandheld ? \"/{phoneDataName}\" : \"/{desktopData}\")");
        page = ReplaceOnce(page, "canvas.className = \"unity-mobile\";", "canvas.className = \"unity-mobile\";\n" + PosterPageExtras + PhonePageExtras);
        page = ReplaceOnce(page, "document.body.appendChild(script);", "if (!isPoster) document.body.appendChild(script);");
        page = ReplaceOnce(page, $"<title>Unity Web Player | {PlayerSettings.productName}</title>",
            "<title>Interactive Audio Sandbox – Deniz Tuglu</title>\n    <style>html { background: #000 }</style>");
        page = ReplaceOnce(page, ".then((unityInstance) => {", ".then((unityInstance) => {" + KeepSoundOn);
        File.WriteAllText(pagePath, page);
        File.Copy(PosterPath, Path.Combine(DesktopPath, "TemplateData", Path.GetFileName(PosterPath)), true);

        Debug.Log($"Web build ready in {Path.GetFullPath(DesktopPath)}");
    }

    private static string FindBuildFile(string path, string extension) =>
        Directory.GetFiles(Path.Combine(path, "Build"))
            .Single(file => Path.GetFileName(file).StartsWith(Path.GetFileName(path) + extension));

    private static string ReplaceOnce(string text, string find, string replacement)
    {
        int index = text.IndexOf(find, StringComparison.Ordinal);
        if (index < 0) throw new Exception($"Unity's web page template changed, could not find: {find}");
        return text.Substring(0, index) + replacement + text.Substring(index + find.Length);
    }
}
