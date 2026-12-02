using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// StreamingAssets のテキストを読む。PCは File、Quest(Android)は UnityWebRequest(APKの中にあるため File では読めない)。無ければ null
public static class StreamingIO
{
    public static string ReadAllText(string name)
    {
        var path = Path.Combine(Application.streamingAssetsPath, name);
#if UNITY_ANDROID && !UNITY_EDITOR
        using (var req = UnityWebRequest.Get(path))
        {
            var op = req.SendWebRequest();
            while (!op.isDone) { }
            return req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : null;
        }
#else
        return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
#endif
    }
}
