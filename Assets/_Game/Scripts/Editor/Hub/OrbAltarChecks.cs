#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Events;

public static class OrbAltarChecks
{
    // Catches early activation, repeated completion events, and removal failing to reset state.
    public static void Run()
    {
        var type = Type.GetType("OrbAltar, Assembly-CSharp");
        if (type == null) throw new Exception("FAIL: OrbAltar behaviour is missing");
        var go = new GameObject("N1_API_test");
        try
        {
            var altar = go.AddComponent(type);
            var set = type.GetMethod("SetFilled");
            var all = type.GetProperty("AllFilled");
            var completion = (UnityEvent)type.GetField("OnAllFilled").GetValue(altar);
            int events = 0; completion.AddListener(() => events++);
            void Fill(int i, bool value) => set.Invoke(altar, new object[] { i, value });
            void Check(bool condition) { if (!condition) throw new Exception("FAIL: altar state/event contract"); }
            Check(!(bool)all.GetValue(altar));
            Fill(0,true); Fill(1,true); Check(!(bool)all.GetValue(altar) && events == 0);
            Fill(2,true); Check((bool)all.GetValue(altar) && events == 1);
            Fill(2,true); Check(events == 1);
            Fill(1,false); Check(!(bool)all.GetValue(altar));
            Fill(1,true); Check((bool)all.GetValue(altar) && events == 2);
            Debug.Log("N1 API: 6 of 6 pass");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
}
#endif
