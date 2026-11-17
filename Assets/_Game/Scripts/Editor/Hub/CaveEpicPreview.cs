using System.IO;
using UnityEditor;
using UnityEngine;

public static class CaveEpicPreview
{
    public static string Folder=>Path.Combine(Path.GetTempPath(),"CaveEpicPreview_20261117");
    static int frame;static SecretCaveDoor door;
    public static string Start()
    {
        if(EditorApplication.isPlaying)return "Stop Play first";
        Directory.CreateDirectory(Folder);door=Object.FindAnyObjectByType<SecretCaveDoor>();frame=0;
        HubShots.OutlineOff=false;HubShots.OutputDir=Folder;EditorApplication.update-=Tick;EditorApplication.update+=Tick;return Folder;
    }
    static void Tick()
    {
        if(!door||EditorApplication.isPlaying){EditorApplication.update-=Tick;return;}
        try
        {
            door.SampleAt(Mathf.Clamp(frame/24f-1,0,8.2f));
            HubShots.Shoot("frame_"+frame.ToString("D4"),new Vector3(126,54,493),new Vector3(125,58,515),75,960,640);
            frame++;
            if(frame>=252){EditorApplication.update-=Tick;door.Snap(false);File.WriteAllText(CaveEpicAudit.Report+"/preview.txt","PASS 252 frames at 24fps; 10.5s including 8.2s opening; "+Folder);}
        }
        catch(System.Exception e){EditorApplication.update-=Tick;door.Snap(false);File.WriteAllText(CaveEpicAudit.Report+"/preview.txt","FAIL "+e);}
    }
    public static string Status()=>"frame="+frame+"/252";
}
