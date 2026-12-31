using UnityEngine;
using System.Collections.Generic;

public class PlazaMap : MonoBehaviour
{
    [System.Serializable] public struct Mark { public int floor; public Rect box; public string title; }
    public List<Mark> marks = new();
    bool visible;
    public bool Visible => visible;
    void Update() { if (Input.GetKeyDown(KeyCode.M)) visible = !visible; }
    void OnGUI()
    {
        if (!visible) return;
        var p = transform.position;
        int level = Mathf.Clamp(Mathf.RoundToInt(p.y / 4) + 1, 1, 4);
        float s = Mathf.Min(Screen.width / 76f, Screen.height / 46f);
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2f,Screen.height/2f,0),Quaternion.identity,Vector3.one*s/16);
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
        void Fill(Rect r, Color c) { GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=Color.white; }
        Fill(new Rect(-590,-350,1180,700),new Color(.025f,.064f,.1f,.97f));
        GUI.Label(new Rect(-560,-338,1120,48),"ONE SUN PLAZA      /      ЭТАЖ  0"+level+"                A    •    ЗАПАД                                  ВОСТОК    •    B",style);
        foreach (var m in marks)
        {
            if(m.floor!=level) continue;
            var b=m.box;
            var r=new Rect(b.x*16,-b.yMax*16,b.width*16,b.height*16);
            if(string.IsNullOrEmpty(m.title) && (b.width<1 || b.height<1)) Fill(r,new Color(.52f,.72f,.76f));
            else GUI.Label(r,m.title,style);
        }
        var point=new Vector2(p.x*16,-p.z*16);
        var mat=GUI.matrix;
        GUIUtility.RotateAroundPivot(transform.eulerAngles.y,point);
        Fill(new Rect(point.x-3,point.y-17,6,16),Color.white);
        Fill(new Rect(point.x-7,point.y-7,14,14),new Color(1,.52f,.15f));
        GUI.matrix=mat;
        GUI.Label(new Rect(-560,280,1120,44),"Оранжевая метка — вы здесь       /       Белая линия — направление взгляда       /       M — закрыть",style);
        GUI.matrix=old;
    }
}




