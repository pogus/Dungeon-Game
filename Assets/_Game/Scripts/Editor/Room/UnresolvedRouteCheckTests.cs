using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

internal static class UnresolvedRouteCheckTests
{
    public static string Run()
    {
        var type = typeof(RoomStudioWindow).Assembly.GetType("UnresolvedRouteCheck");
        if (type == null) return "FAIL: missing unresolved report gate";
        var method = type.GetMethod("IsCurrentPass", BindingFlags.Public | BindingFlags.Static);
        if (method == null) return "FAIL: missing IsCurrentPass";
        const string prefab = "Assets/_Game/Rooms/KeepersCache_Room.prefab";
        const string report = "Library/RoomStudio/phase2-gate-test.json";
        bool Check() => (bool)method.Invoke(null, new object[] { prefab, report });
        try
        {
            if (File.Exists(report)) File.Delete(report);
            if (Check()) return "FAIL: missing evidence accepted";
            File.WriteAllText(report, "{broken");
            if (Check()) return "FAIL: malformed evidence accepted";
            var hash = AssetDatabase.GetAssetDependencyHash(prefab).ToString();
            File.WriteAllText(report, "{\"schema\":1,\"status\":\"FAIL\",\"prefab\":\""+prefab+"\",\"dependencyHash\":\""+hash+"\"}");
            if (Check()) return "FAIL: failed evidence accepted";
            File.WriteAllText(report, "{\"schema\":1,\"status\":\"PASS\",\"prefab\":\""+prefab+"\",\"dependencyHash\":\"stale\"}");
            if (Check()) return "FAIL: stale evidence accepted";
            return "PASS: missing, malformed, failed and stale evidence rejected";
        }
        finally { if (File.Exists(report)) File.Delete(report); }
    }
}
