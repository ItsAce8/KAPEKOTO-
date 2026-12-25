#if UNITY_EDITOR || PLAYER_CHECK
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static CoffeeChecks;
using static GameState;

// Two separate Windows launches verify persistence without touching the player's real flag.
public class ShiftBenchmark : MonoBehaviour
{
    GameManager game;
    CustomerManager shop;
    CupHandler hand;
    bool returning,views,measuring,endurance;
    double start;
    int collections;
    readonly List<float> frames=new(20000);

    [RuntimeInitializeOnLoadMethod]
    static void Launch()
    {
        var args=System.Environment.GetCommandLineArgs();
        bool second=System.Array.IndexOf(args,"-shiftReturn")>=0;
        bool longRun=System.Array.IndexOf(args,"-endurance")>=0;
        if(!second && !longRun && System.Array.IndexOf(args,"-shiftCheck")<0) return;
        var test=FindAnyObjectByType<GameManager>().gameObject.AddComponent<ShiftBenchmark>();
        test.endurance=longRun;
        test.returning=second;
        test.views=System.Array.IndexOf(args,"-shiftViews")>=0;
    }

    void Update()
    {
        if(!measuring) return;
        double now=Time.realtimeSinceStartupAsDouble;
        float ms=(float)((now-last)*1000);
        last=now;
        frames.Add(ms);
        if(ms>50) Debug.Log($"Shift long frame {ms:F1}ms at {now-start:F3}s");
    }

    void View(string label)
    {
        if(!views) return;
        var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
        File.WriteAllBytes(Path.Combine(Application.dataPath,"../../../Library/Shift"+label+".rgb"),image.GetRawTextureData());
        Destroy(image);
    }

    void Click(string action)
    {
        Canvas.ForceUpdateCanvases();
        var button=game.Hud.FindAction(action);
        var data=new PointerEventData(EventSystem.current){position=button.transform.position};
        var hits=new List<RaycastResult>();
        EventSystem.current.RaycastAll(data,hits);
        Require(hits.Count>0 && hits[0].gameObject==button.gameObject,"button "+action);
        double clicked=Time.realtimeSinceStartupAsDouble;
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerClickHandler);
        StartCoroutine(CheckFrame(game.State,action,clicked));
    }

    IEnumerator CheckFrame(GameState expected,string caption,double began)
    {
        yield return new WaitForEndOfFrame();
        Require(expected==game.State,"unexpected screen after "+caption);
        if(caption!="Restart") Debug.Log($"Shift {caption} to {expected} rendered {(Time.realtimeSinceStartupAsDouble-began)*1000:F2}ms");
    }

    IEnumerator Press(Key key=Key.E)
    {
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
        yield return new WaitForEndOfFrame();
    }

    IEnumerator Serve(bool teach)
    {
        double waiting=Time.timeAsDouble;
        while(shop.Active==null && Time.timeAsDouble-waiting<18) yield return null;
        var order=shop.Active;
        Require(order!=null,"active");
        Rack(hand,order.Recipe.Small,order.Paper);
        yield return Press();
        Require(hand.Held,"rack");
        foreach(var id in order.Recipe.Steps)
        {
            var s=hand.stations[(int)id];
            Aim(hand,s.transform.position.x,3.08f,s.dock.position+new Vector3(.09f,.1f,0));
            yield return Press();
            yield return Press();
            Require(s.Occupant && s.Occupant.Busy,"start "+id);
            if(teach && id==Ingredient.Espresso)
            {
                yield return new WaitForSecondsRealtime(1);
                yield return new WaitForEndOfFrame();
                View("Practice");
                yield return Press(Key.J);
                Require(game.State==Book && !CursorLocked(),"J");
                View("Book");
                float progress=s.Occupant.Progress;
                yield return new WaitForSecondsRealtime(.7f);
                Require(s.Occupant.Progress==progress,"suspended");
                yield return Press(Key.Escape);
                Require(game.State==Paused,"back");
                View("Pause");
                Click("Resume");
            }
            while(s.Occupant.Busy) yield return null;
            yield return new WaitForEndOfFrame();
            yield return Press();
            Require(hand.Held,"retrieve "+id);
        }
        while(order.Elapsed<(endurance?16:9) && !shop.Training) yield return null;
        while(order.Guest.State==CustomerState.ToTable || order.Guest.State==CustomerState.ToPickup) yield return null;
        OrderChecks.DestinationAim(shop,order.Destination);
        yield return Press();
        Require(order.Status==OrderStatus.Served && !hand.Held,"delivery "+order.Number);
        Debug.Log($"Shift served {order.Number} {order.Recipe.Name} paper={order.Paper} remaining={game.Remaining:F3}");
    }

    bool CursorLocked()=>Cursor.lockState==CursorLockMode.Locked;

    double last;
    void Measure()
    {
        last=start=Time.realtimeSinceStartupAsDouble;
        collections=System.GC.CollectionCount(0);
        frames.Clear();
        measuring=true;
    }

    void Report()
    {
        measuring=false;
        double elapsed=Time.realtimeSinceStartupAsDouble-start;
        Debug.Log("Shift collections="+(System.GC.CollectionCount(0)-collections));
        frames.Sort();
        Debug.Log($"Shift {game.State} {elapsed:F3}s frames={frames.Count} fps={frames.Count/elapsed:F2} p95={frames[(int)(frames.Count*.95f)]:F2} max={frames[^1]:F2} slow={frames.FindAll(f=>f>33.4f).Count} sales={shop.Sales} tips={shop.Tips} served={shop.Completed} expired={shop.Expired} missed={game.Missed} satisfaction={game.Satisfaction}");
    }

    void Snapshot(string stage)
    {
        int managers=FindObjectsByType<GameManager>().Length;
        int systems=FindObjectsByType<EventSystem>().Length;
        int cups=FindObjectsByType<Cup>().Length;
        int customers=FindObjectsByType<Customer>().Length;
        int canvases=FindObjectsByType<Canvas>(FindObjectsInactive.Include).Length;
        long heap=UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong();
        long used=UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        Debug.Log($"QA {stage} heap={heap} used={used} GC={System.GC.CollectionCount(0)} managers={managers} events={systems} cups={cups} customers={customers} canvases={canvases}");
        Require(managers==1 && systems==1,"singletons");
        if(game.State==Ready) Require(cups==0 && customers==1,"cleanup");
    }

    IEnumerator Endurance()
    {
        Snapshot("initial");
        for(int i=0;i<20;i++)
        {
            game.Begin(true);
            yield return new WaitForSecondsRealtime(.35f);
            game.ToggleBook();
            yield return null;
            Require(game.State==Book,"book");
            game.ToggleBook();
            game.Resume();
            yield return null;
            game.Pause();
            game.Begin(true);
            yield return null;
            game.Home();
            yield return null;
        }
        Snapshot("reset");
        int choice=0;
        for(int i=0;i<10;i++)
        {
            game.Begin(false);
            Measure();
            if(i!=1)
            {
                for(int n=0;n<5;n++)
                {
                    shop.TestChoice=choice++%12;
                    yield return Serve(false);
                }
                Require(game.State==Victory && shop.Completed==5,"win");
            }
            else
            {
                double suspended=0;
                while(game.Playing || game.State==Paused)
                {
                    if(game.State==Paused)
                    {
                        Debug.Log($"QA paused focus={Application.isFocused} remaining={game.Remaining}");
                        double pausedAt=Time.realtimeSinceStartupAsDouble;
                        while(!Application.isFocused) yield return null;
                        game.Resume();
                        suspended+=Time.realtimeSinceStartupAsDouble-pausedAt;
                        last=Time.realtimeSinceStartupAsDouble;
                    }
                    yield return null;
                }
                Require(game.State==Failure && game.Missed==6 && System.Math.Abs(Time.realtimeSinceStartupAsDouble-start-suspended-300)<.5,
                    $"timeout state={game.State} remaining={game.Remaining} missed={game.Missed}");
            }
            Report();
            Snapshot("result "+i);
            game.Home();
            yield return null;
            yield return new WaitForEndOfFrame();
            Snapshot("cleanup "+i);
        }
        Debug.Log("QA endurance passed");
        Application.Quit();
    }

    IEnumerator Start()
    {
        yield return new WaitForEndOfFrame();
        game=GetComponent<GameManager>();
        hand=GetComponent<CupHandler>();
        shop=hand.customers;
        Debug.Log($"Shift ready {Time.realtimeSinceStartup:F2}s {Screen.width}x{Screen.height} {Screen.currentResolution.refreshRateRatio.value:F1}Hz");
        Require(Time.timeScale==1 && game.State==Ready,"ready");
        if(endurance) { yield return Endurance(); yield break; }
        if(!returning)
        {
            game.TestPreference(true);
            game.Home();
            yield return new WaitForEndOfFrame();
            View("Ready");
            Click("Play");
            Require(game.State==Practice,"first");
            yield return Serve(true);
            Require(game.State==TrialComplete && game.Practiced && shop.Sales==0,"trial");
            View("Trial");
            Click("Try Again");
            yield return Serve(false);
            Click("Proceed to Game");
            Measure();
            Require(shop.Spawned==0 && shop.Completed==0 && game.Clock=="05:00","fresh");
            int[] choices={0,7,2,9,5};
            for(int i=0;i<choices.Length;i++)
            {
                shop.TestChoice=choices[i];
                yield return Serve(false);
                Require(shop.Completed==i+1,"count");
                if(i==1) View("Challenge");
            }
            Report();
            Require(game.State==Victory && !CursorLocked() && game.Satisfaction==100,"victory");
            View("Victory");
            double retry=Time.realtimeSinceStartupAsDouble;
            Click("Play Again");
            yield return new WaitForEndOfFrame();
            Debug.Log($"Shift victory retry rendered {(Time.realtimeSinceStartupAsDouble-retry)*1000:F2}ms");
            for(int i=0;i<12;i++)
            {
                yield return new WaitForSecondsRealtime(.3f);
                yield return Press(Key.Escape);
                Require(game.State==Paused,"pause");
                Click("Restart");
                Require(game.Clock=="05:00" && shop.Guests.Count==0 && !hand.Held,"restart");
            }
            yield return new WaitForEndOfFrame();
            Require(FindObjectsByType<GameManager>().Length==1 && FindObjectsByType<Customer>().Length<=2 &&
                FindObjectsByType<Cup>().Length==0,"objects");
        }
        else
        {
            Require(game.Practiced,"persisted");
            Click("Play");
            Measure();
            Require(game.State==Challenge && game.Clock=="05:00","return");
            int sample=0;
            while(game.Playing)
            {
                yield return new WaitForEndOfFrame();
                if(game.Remaining<=270-30*sample)
                {
                    Debug.Log($"Shift clock {game.Clock} expired={shop.Expired} guests={shop.Guests.Count}");
                    sample++;
                }
            }
            Report();
            Require(game.State==Failure && !CursorLocked() && game.Clock=="00:00" && game.Missed==6 &&
                shop.Sales==0 && System.Math.Abs(Time.realtimeSinceStartupAsDouble-start-300)<.2,"failure");
            View("Failure");
            Click("Play Again");
            Require(game.Playing && game.Missed==0,"retry");
            yield return new WaitForEndOfFrame();
            yield return Press(Key.Escape);
            Require(game.State==Paused,"after retry");
            Click("Main Menu");
            yield return new WaitForEndOfFrame();
            Click("Return to Main Menu");
            Require(game.State==Ready,"home");
            game.TestPreference(true);
        }
        Debug.Log("Shift standalone passed");
        game.Home();
        Application.Quit();
    }
}
#endif
