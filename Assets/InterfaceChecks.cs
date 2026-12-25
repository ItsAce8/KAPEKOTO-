#if UNITY_EDITOR || PLAYER_CHECK
using UnityEngine;
using UnityEngine.Profiling;
using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.IO;
using static CoffeeChecks;

// Compare real time at input with Unity's timestamp for the beginning of the frame.
public class InterfaceChecks : MonoBehaviour
{
    static double Now=>Time.realtimeSinceStartupAsDouble;
    GameManager game;
    CustomerManager shop;
    static bool Flag(string value)=>Array.IndexOf(Environment.GetCommandLineArgs(),value)>=0;

#if PLAYER_CHECK
    static double sceneStart,renderStart,renderEnd;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void StartProbe()
    {
        if(!Flag("-uiProbe")) return;
        sceneStart=Now;
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=BeginCamera;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=EndCamera;
    }

    static void BeginCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
    {
        renderStart=Now;
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=BeginCamera;
    }

    static void EndCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
    {
        renderEnd=Now;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=EndCamera;
    }
#endif

#if UNITY_EDITOR
    // Render above the physical display limit in the editor's final Play Mode check.
    public static void CheckLargeScreens()
    {
        var session=FindAnyObjectByType<GameManager>();
        var camera=Camera.main;
        var canvases=FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        foreach(int width in new[]{1600,1920})
        {
            int height=width*9/16;
            var rt=RenderTexture.GetTemporary(width,height,24);
            camera.targetTexture=rt;
            foreach(var ui in canvases)
            {
                ui.GetComponent<CanvasScaler>().enabled=false;
                ui.renderMode=RenderMode.ScreenSpaceCamera;
                ui.worldCamera=camera;
                ui.planeDistance=1;
                // Both ratios are equal at 16:9.
                ui.scaleFactor=width/1280f;
            }
            void Render()
            {
                Canvas.ForceUpdateCanvases();
                camera.Render();
                foreach(var button in FindObjectsByType<Button>())
                {
                    var corners=new Vector3[4];
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    foreach(var point in corners)
                    {
                        var pos=camera.WorldToViewportPoint(point);
                        Require(pos.x>=0 && pos.x<=1 && pos.y>=0 && pos.y<=1,"offscreen "+button.name);
                    }
                }
                foreach(var text in FindObjectsByType<Text>())
                    Require(text.preferredHeight<=text.rectTransform.rect.height+3,"text overflow "+text.text);
            }
            session.Home(); Render();
            session.HelpPage(); Render();
            session.Begin(true); session.Advance(8);
            session.GetComponent<CustomerManager>().RefreshPanel(); Render();
            session.ToggleBook(); Render();
            session.ToggleBook(); Render();
            session.Begin(false); session.Advance(300); Render();
            camera.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);
            Debug.Log($"UI rendered offscreen {width}x{height}");
        }
    }
#endif

    [RuntimeInitializeOnLoadMethod]
    static void Launch()
    {
        if(Flag("-uiProbe") || Flag("-uiCheck")) FindAnyObjectByType<GameManager>().gameObject.AddComponent<InterfaceChecks>();
    }

    IEnumerator Transition(string name,Action action)
    {
        double begin=Now, frame=Time.unscaledTimeAsDouble;
        int collections=GC.CollectionCount(0);
        long memory=Profiler.GetMonoUsedSizeLong();
        action();
        double input=Now;
        yield return null;
        double update=Now;
        double unity=Time.unscaledTimeAsDouble-frame;
        double remaining=game.Remaining;
        yield return new WaitForEndOfFrame();
        double end=Now;
        yield return new WaitForEndOfFrame();
        Debug.Log($"Probe {name} unity={unity*1000:F2}ms input={(input-begin)*1000:F2} nextUpdate={(update-begin)*1000:F2} rendered={(end-begin)*1000:F2} nextFrame={(Now-end)*1000:F2} remaining={remaining:F3} GC={GC.CollectionCount(0)-collections} managedKB={(Profiler.GetMonoUsedSizeLong()-memory)/1024}");
    }

    IEnumerator Start()
    {
        game=GetComponent<GameManager>();
        shop=GetComponent<CustomerManager>();
        double start=Now;
        yield return new WaitForEndOfFrame();
        Debug.Log($"Probe startup={Now:F3} firstRender={(Now-start)*1000:F2}ms {Screen.width}x{Screen.height}");
        if(Flag("-uiCheck"))
        {
            yield return Navigation();
            yield break;
        }
#if PLAYER_CHECK
        Debug.Log($"Probe CPU timeline ms beforeScene={sceneStart*1000:F1} sceneToStart={(start-sceneStart)*1000:F1} HUD={GameHUD.setupMs:F1} fontsWithinHUD={GameHUD.fontMs:F1} beforeCamera={(renderStart-start)*1000:F1} camera={(renderEnd-renderStart)*1000:F1} afterCamera={(Now-renderEnd)*1000:F1}");
#endif
        if(Flag("-menuOnly")) yield return Transition("no input",()=>{});
        yield return Transition("first",()=>game.Begin(Flag("-practiceProbe")));
        yield return new WaitForSecondsRealtime(1);
        game.Pause();
        yield return new WaitForEndOfFrame();
        yield return Transition("restart",()=>game.Begin(false));
        game.Pause();
        game.Home();
        yield return new WaitForEndOfFrame();
        yield return Transition("menu challenge",()=>game.Begin(false));
        game.Home();
        Application.Quit();
    }

    void Inspect(string label)
    {
        foreach(var button in FindObjectsByType<Button>())
        {
            var position=button.transform.position;
            Require(position.x>0 && position.y>0 && position.x<Screen.width && position.y<Screen.height,button.name);
            var data=new PointerEventData(EventSystem.current){position=position};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(data,hits);
            Require(hits.Count>0 && hits[0].gameObject==button.gameObject,"ray "+button.name);
        }
        foreach(var text in FindObjectsByType<Text>())
            if(text.text.Length>0 && text.preferredHeight>text.rectTransform.rect.height+2)
                Debug.Log($"UI overflow {label} {text.text.Split('\n')[0]} {text.preferredHeight}/{text.rectTransform.rect.height}");
        if(!Flag("-uiViews") || label.StartsWith("Scale")) return;
        var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
        File.WriteAllBytes(Path.Combine(Application.dataPath,"../../../Library/UI"+label+".rgb"),image.GetRawTextureData());
        Destroy(image);
    }

    void Click(string name)
    {
        var button=game.Hud.FindAction(name);
        ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerClickHandler);
    }

    IEnumerator Sample(string label,int count=65)
    {
        yield return new WaitForEndOfFrame();
        Inspect(label);
        yield return new WaitForEndOfFrame();
        int gc=GC.CollectionCount(0);
        double start=Now,last=start,max=0;
        for(int i=0;i<count;i++)
        {
            yield return new WaitForEndOfFrame();
            max=Math.Max(max,Now-last);
            last=Now;
        }
        Debug.Log($"UI {label} {count/(last-start):F2} fps max={max*1000:F1}ms GC={GC.CollectionCount(0)-gc}");
    }

    IEnumerator Navigation()
    {
        if(Flag("-matrix"))
        {
            foreach(var size in new[]{new Vector2Int(1024,768),new Vector2Int(1366,768),
                new Vector2Int(1600,900),new Vector2Int(1920,1080),new Vector2Int(1280,720)})
            {
                Screen.SetResolution(size.x,size.y,FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(.6f);
                yield return new WaitForEndOfFrame();
                Debug.Log($"UI scale target {size} actual {Screen.width}x{Screen.height}");
                Inspect("ScaleHome");
                Click("How to Play");
                yield return new WaitForEndOfFrame();
                Inspect("ScaleHelp");
                Click("Practice Trial");
                game.Advance(6);
                yield return new WaitForEndOfFrame();
                Inspect("ScalePractice");
                game.ToggleBook();
                yield return new WaitForEndOfFrame();
                Inspect("ScaleBook");
                game.ToggleBook();
                yield return new WaitForEndOfFrame();
                Inspect("ScalePause");
                game.Home();
            }
        }
        yield return Sample("Home");
        Require(shop.Guests.Count==0 && game.Remaining==game.duration,"menu");
        Click("How to Play");
        yield return Sample("Help");
        Click("Back");
        yield return new WaitForEndOfFrame();
        Click("Exit Game");
        yield return Sample("Exit");
        Click("Cancel");
        Click("How to Play");
        var practice=game.Hud.FindAction("Practice Trial");
        Click("Practice Trial");
        practice.onClick.Invoke();
        Require(game.State==GameState.Practice && shop.Guests.Count==0,"double activation");
        yield return new WaitForSecondsRealtime(5);
        yield return Sample("Practice");
        game.Pause();
        yield return Sample("Paused");
        Click("Recipe Book");
        yield return Sample("Book");
        Click("Back to Pause");
        Click("Resume");
        Require(game.Playing && shop.Training,"resume");
        game.Pause();
        Click("Main Menu");
        yield return Sample("Return");
        Click("Cancel");
        Require(game.State==GameState.Paused,"cancel");
        Click("Main Menu");
        Click("Return to Main Menu");
        int canvases=FindObjectsByType<Canvas>(FindObjectsInactive.Include).Length;
        for(int i=0;i<6;i++)
        {
            game.Begin(false);
            game.Pause();
            Click("Restart");
            game.Pause();
            Click("Main Menu");
            Click("Return to Main Menu");
            yield return new WaitForEndOfFrame();
        }
        Require(FindObjectsByType<Canvas>(FindObjectsInactive.Include).Length==canvases &&
            FindObjectsByType<EventSystem>().Length==1 && FindObjectsByType<Customer>().Length==1 &&
            FindObjectsByType<Cup>().Length==0 && FindObjectsByType<GameManager>().Length==1,"duplicates");
        game.Begin(false);
        shop.TestChoice=5;
        yield return new WaitForSecondsRealtime(5);
        yield return Sample("Challenge");
        game.Advance(game.Remaining);
        yield return Sample("Failure");
        yield return Transition("failure retry",()=>Click("Play Again"));
        game.Home();
        Click("Exit Game");
        yield return new WaitForEndOfFrame();
        Debug.Log("UI navigation passed");
        Click("Exit Game");
    }
}
#endif
