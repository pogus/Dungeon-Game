#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class TempleHeadsA5
{
    public const string Dir = "Assets/_Game/Art/Hub/Temple/A5";
    [MenuItem("Tools/Reliquary/Temple/A5 Build head states")]
    public static void Build()
    {
        var c = TempleAwakeningP6Build.Controller;
        c.PreviewReset();
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple", "A5");
        var states = c.GetComponent<TempleHeadStates>();
        if (!states) states = c.gameObject.AddComponent<TempleHeadStates>();
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset");
        var entries = new List<TempleHeadStates.Head>();
        Color[] colours = { new Color(2f,1.6f,.15f), new Color(2f,.18f,.12f), new Color(.2f,.65f,2f),
            new Color(.2f,1.8f,.45f), new Color(1.25f,.3f,2f), new Color(2f,.7f,.12f) };
        int[] glyphs = RuneSequence.Band(6, lib.Count, RuneSequence.SeedFrom("A5/MasterHeads"));
        int i = 0;
        foreach (var p in c.parts)
        {
            if (p.kind != TempleAwakeningP6.Kind.Head || !p.tr) continue;
            var rune = p.tr.Find("A5_MasterRune");
            if (!rune) { rune = new GameObject("A5_MasterRune").transform; rune.SetParent(p.tr, false); }
            float y = i < 2 ? 1.08f : i < 4 ? 1.82f : .72f;
            float z = i < 2 ? -.46f : i < 4 ? -.36f : -.81f;
            rune.localPosition = new Vector3(0f,y,z); rune.localRotation = Quaternion.identity;
            rune.localScale = Vector3.one * (i < 2 ? .8f : i < 4 ? 1f : .85f);
            float height = i < 2 ? .65f : i < 4 ? .38f : .28f;
            string meshPath = Dir + "/MasterRune_" + i + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(meshPath);
            if (!mesh) { mesh = RuneMeshBuilder.BuildBand(lib,new[]{glyphs[i]},height,0f,false,"HeadMaster_"+i); AssetDatabase.CreateAsset(mesh,meshPath); }
            var mf = rune.GetComponent<MeshFilter>(); if (!mf) mf = rune.gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
            var mr = rune.GetComponent<MeshRenderer>(); if (!mr) mr = rune.gameObject.AddComponent<MeshRenderer>();
            string matPath = Dir + "/MasterRune_" + i + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Reliquary/Portal/Rune")); AssetDatabase.CreateAsset(mat,matPath); }
            mat.SetTexture("_BaseMap",lib.atlas); mat.SetFloat("_Solid",0f); mat.SetFloat("_Reveal",1.2f); mat.SetFloat("_Glow",0f);
            mat.SetColor("_Color",colours[i]); mat.SetColor("_DormantColor",new Color(.035f,.035f,.025f)); EditorUtility.SetDirty(mat);
            mr.sharedMaterial = mat;
            entries.Add(new TempleHeadStates.Head { eyes=p.glow, rune=mr, glyph=glyphs[i], colour=colours[i], appearsAt=p.a });
            i++;
        }
        states.heads=entries.ToArray(); c.headStates=states;
        states.Evaluate(0f); EditorUtility.SetDirty(states); EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        Debug.Log("A5 built "+i+" heads, 24 new vertices; colours and glyph IDs in TempleHeadStates.heads");
    }
}
#endif
