using UnityEngine;
using System.Collections.Generic;

public enum CustomerState { Entering, Advancing, Waiting, Ordering, ToTable, ToPickup, Seated, Pickup, Drinking, Leaving }

// The prefab supplies shared meshes and a material. Only the moving joints need animation.
public class Customer : MonoBehaviour
{
    public Mesh box, head;
    public Material fabric;
    public CustomerState State { get; set; }
    public readonly Queue<Vector3> Path = new();
    public int Table { get; set; } = -1;
    public float Stay { get; set; }
    public CustomerOrder Order { get; set; }
    public Transform Grip { get; private set; }
    Transform body, face, wrist;
    readonly Transform[] arms = new Transform[2], thighs = new Transform[2], knees = new Transform[2];
    float clock;

    static Transform Joint(Transform parent, string name, float x, float y, float z)
    {
        var part = new GameObject(name).transform;
        part.SetParent(parent,false);
        part.localPosition = new Vector3(x,y,z);
        return part;
    }

    public void Dress(int variant, bool cashier = false)
    {
        int i = variant % 4;
        transform.localScale = Vector3.one * new float[]{1,1.04f,.96f,1.01f}[i];
        // Skin, hair, shirt, trim and trousers from customer-models.js.
        int[] colors = i switch {
            0 => new[]{0xb87951,0x2c2020,0x39786e,0xeadbbd,0x35445a},
            1 => new[]{0xe1a988,0x583226,0xb4673d,0x422f35,0x524945},
            2 => new[]{0x825039,0x271d1c,0x6a5e90,0xecd1bc,0x2f353c},
            _ => new[]{0xf2c59e,0xa85c30,0xb99b4f,0x526664,0x4f6265}
        };
        int skin=colors[0], hair=colors[1], shirt=colors[2], trim=colors[3], pants=colors[4];
        var block = new MaterialPropertyBlock();
        void Part(Transform parent, int rgb, float x,float y,float z,float w,float h,float d,bool round=false)
        {
            var mesh = DrinkVisuals.Part(parent,round?"Contour":"Detail",fabric,round?head:box);
            mesh.transform.localPosition = new Vector3(x,y,z);
            mesh.transform.localScale = new Vector3(w,h,d);
            DrinkVisuals.Tint(mesh,new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255),block);
            mesh.enabled = true;
        }
        body=Joint(transform,"Body",0,0,0);
        Part(body,shirt,0,1.03f,0,.35f,.46f,.23f);
        Part(body,pants,0,.78f,0,.28f,.15f,.21f);
        Part(body,trim,0,1.05f,.12f,.08f,.40f,.012f);
        Part(body,trim,.102f,1.13f,.12f,.065f,.065f,.014f);
        Part(body,skin,0,1.30f,0,.102f,.11f,.1f);
        if(cashier)
        {
            Part(body,0x352b27,0,.99f,.125f,.26f,.36f,.023f);
            Part(body,0xedd6a8,.046f,1.11f,.142f,.103f,.037f,.015f);
        }
        face=Joint(body,"Face",0,1.48f,0);
        Part(face,skin,0,0,0,.132f,.164f,.122f,true);
        Part(face,hair,0,.094f,-.018f,.139f,.094f,.127f,true);
        Part(face,skin,0,-.015f,.122f,.038f,.043f,.033f);
        Part(face,0x66372f,0,-.069f,.111f,.051f,.012f,.013f);
        if(i==0) Part(face,hair,0,.14f,-.094f,.075f,.071f,.069f,true);
        if(i==1) Part(face,shirt,0,.093f,.098f,.23f,.026f,.14f);
        if(i==3) Part(face,hair,0,-.012f,-.064f,.259f,.29f,.112f);
        for(int j=0;j<2;j++)
        {
            int side=j==0?-1:1;
            Part(face,skin,.127f*side,-.012f,0,.038f,.067f,.056f);
            Part(face,0x2e2526,.046f*side,.023f,.116f,.025f,.019f,.014f);
            if(i==0 || i==3)
            {
                Part(face,0x26292d,.049f*side,.044f,.119f,.073f,.011f,.018f);
                Part(face,0x26292d,.079f*side,.020f,.116f,.01f,.044f,.018f);
            }
            arms[j]=Joint(body,"Shoulder",side*.202f,1.18f,0);
            Part(arms[j],shirt,0,-.11f,0,.115f,.27f,.13f);
            Part(arms[j],skin,0,-.254f,.016f,.087f,.13f,.096f);
            thighs[j]=Joint(body,"Hip",side*.079f,.757f,0);
            Part(thighs[j],pants,0,-.18f,0,.124f,.39f,.15f);
            knees[j]=Joint(thighs[j],"Knee",0,-.364f,0);
            Part(knees[j],pants,0,-.145f,0,.108f,.31f,.12f);
            Part(knees[j],0x303035,0,-.325f,.04f,.114f,.105f,.222f);
        }
        wrist=Joint(arms[1],"Wrist",0,-.31f,.034f);
        Grip=Joint(body,"Drink",0,0,0);
    }

    public void Animate(float dt, bool walking, float drinkingTime, bool working=false)
    {
        clock+=dt;
        bool seated=State==CustomerState.Seated || State==CustomerState.Drinking;
        bool carrying=Grip.childCount>0;
        float stride=walking?Mathf.Sin(clock*11)*.53f:0;
        float breath=Mathf.Sin(clock*3)*.01f;
        float sip=State==CustomerState.Drinking?Mathf.Pow(Mathf.Max(0,Mathf.Sin(drinkingTime*Mathf.PI/1.9f)),2):0;
        body.localPosition=Vector3.up*(seated?-.35f+breath*.25f:Mathf.Abs(stride)*.052f+breath);
        const float deg=Mathf.Rad2Deg;
        face.localRotation=Quaternion.Euler(deg*(working?.16f:seated?.07f:0),walking?0:deg*Mathf.Sin(clock*1.7f)*.11f,0);
        for(int j=0;j<2;j++)
        {
            float swing=j==0?-stride:stride;
            float reach=j==1 && carrying?-1.30f-sip*1.15f:-swing;
            if(j==1 && working) reach=-.9f+Mathf.Sin(clock*24)*.16f;
            arms[j].localRotation=Quaternion.Euler(deg*reach,0,deg*(j==0?-.08f:carrying?.24f-sip*.60f:.08f));
            thighs[j].localRotation=Quaternion.Euler(seated?-90:deg*swing,0,0);
            knees[j].localRotation=Quaternion.Euler(seated?90:deg*Mathf.Max(0,swing)*.55f,0,0);
        }
        if(carrying) Grip.localPosition=body.InverseTransformPoint(wrist.position)+new Vector3(0,-.005f,.034f);
    }
}
