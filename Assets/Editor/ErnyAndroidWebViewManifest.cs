#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

internal sealed class ErnyAndroidWebViewManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        var manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        var manifest = XDocument.Load(manifestPath, LoadOptions.PreserveWhitespace);
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var activity = manifest.Root?.Element("application")?.Elements("activity")
            .FirstOrDefault(element => (string)element.Attribute(android + "name")
                == "com.google.firebase.MessagingUnityPlayerActivity");
        if (activity == null || (string)activity.Attribute(android + "hardwareAccelerated") == "true") return;

        // Unity disables native acceleration when generating its activity manifest.
        activity.SetAttributeValue(android + "hardwareAccelerated", "true");
        manifest.Save(manifestPath, SaveOptions.DisableFormatting);
    }
}
#endif
