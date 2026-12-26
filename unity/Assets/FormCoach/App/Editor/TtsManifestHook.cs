using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace FormCoach.App.Editor
{
    /// <summary>
    /// Android 11+ (API 30+) requires a &lt;queries&gt; entry for ACTION_TTS_SERVICE so
    /// android.speech.tts.TextToSpeech can discover the device TTS engine.
    /// </summary>
    public sealed class TtsManifestHook : IPostGenerateGradleAndroidProject
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";
        const string TtsAction = "android.intent.action.TTS_SERVICE";

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath)) return;

            var doc = new XmlDocument();
            doc.Load(manifestPath);
            var root = doc.DocumentElement;
            if (root == null) return;

            foreach (XmlNode node in root.ChildNodes)
            {
                if (node.Name == "queries" && node.InnerXml.Contains(TtsAction))
                    return;
            }

            var queries = doc.CreateElement("queries");
            var intent = doc.CreateElement("intent");
            var action = doc.CreateElement("action");
            var attr = doc.CreateAttribute("android", "name", AndroidNs);
            attr.Value = TtsAction;
            action.Attributes.Append(attr);
            intent.AppendChild(action);
            queries.AppendChild(intent);
            root.AppendChild(queries);
            doc.Save(manifestPath);
        }
    }
}
