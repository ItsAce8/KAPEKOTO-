#if UNITY_EDITOR || PLAYER_CHECK
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using static CoffeeChecks;

// Optional standalone test. A normal launch never starts this driver.
public class OrderBenchmark : MonoBehaviour
{
    readonly List<float> frames=new(10000);
    bool measuring,views;
    CupHandler hand;
    CustomerManager shop;

    [RuntimeInitializeOnLoadMethod]
    static void Launch()
    {
        var args=System.Environment.GetCommandLineArgs();
        if(System.Array.IndexOf(args,"-orderCheck")<0) return;
        var test=FindAnyObjectByType<CupHandler>().gameObject.AddComponent<OrderBenchmark>();
        test.views=System.Array.IndexOf(args,"-orderViews")>=0;
    }

    void Update()
    {
        if(measuring) frames.Add(Time.unscaledDeltaTime*1000);
    }

    IEnumerator Press()
    {
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.E));
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
        yield return new WaitForEndOfFrame();
    }

    void Capture(string label)
    {
        if(!views) return;
        var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
        File.WriteAllBytes(Path.Combine(Application.dataPath,"../../../Library/Order"+label+".rgb"),image.GetRawTextureData());
        Destroy(image);
    }

    void Report(int cycle)
    {
        frames.Sort();
        double seconds=0;
        foreach(var f in frames) seconds+=f*.001;
        Debug.Log($"Orders cycle={cycle} fps={frames.Count/seconds:F2} p95={frames[(int)(frames.Count*.95f)]:F2} max={frames[^1]:F2} ms guests={shop.Guests.Count} cups={FindObjectsByType<Cup>().Length} sales={shop.Sales} tips={shop.Tips}");
        frames.Clear();
    }

    IEnumerator Start()
    {
        yield return new WaitForEndOfFrame();
        Debug.Log($"Orders ready {Time.realtimeSinceStartup:F2}s {Screen.width}x{Screen.height} {Screen.currentResolution.refreshRateRatio.value:F1}Hz");
        hand=GetComponent<CupHandler>();
        shop=hand.customers;
        Require(PlayerChecks.Verify(),"movement");
        Verify();
        yield return new WaitForEndOfFrame();
        shop.TestChoice=0;
        shop.PausedForChecks=false;
        Aim(hand,-1.55f,-2.6f,new Vector3(0,1.1f,-5));
        yield return new WaitForSeconds(1.3f);
        yield return new WaitForEndOfFrame();
        Capture("Entry");
        Aim(hand,-.87f,-1.62f,new Vector3(1.17f,1,.45f));
        for(int i=0;i<60;i++)
        {
            if(i==12) Time.timeScale=4;
            float start=Time.time;
            while(shop.Active==null && Time.time-start<25) yield return null;
            var order=shop.Active;
            Require(order!=null && order.Number==i+1 && order.Paper==(i%12>=6),"order "+i);
            if(i==0)
            {
                yield return new WaitForEndOfFrame();
                Capture("Cashier");
            }
            shop.TestChoice=(i+1)%12;
            Rack(hand,order.Recipe.Small,order.Paper);
            yield return Press();
            Require(hand.Held,"cup");
            measuring=true;
            foreach(var id in order.Recipe.Steps)
            {
                var s=hand.stations[(int)id];
                Aim(hand,s.transform.position.x,3.08f,s.dock.position+new Vector3(.09f,.1f,0));
                yield return Press();
                yield return Press();
                Require(s.Occupant && s.Occupant.Busy,"dispense "+id);
                float began=Time.time;
                while(s.Occupant.Busy) yield return new WaitForEndOfFrame();
                if(i<12) Debug.Log($"Dose {id} {Time.time-began:F3}");
                if(i==5 && id==Ingredient.Chocolate) Capture("Steps");
                yield return Press();
                Require(hand.Held && hand.Held.Has(id),"retrieve");
            }
            measuring=false;
            if(i==0)
            {
                Aim(hand,-.95f,-2.25f,new Vector3(1.3f,.87f,-1.28f));
                while(order.Elapsed<12) yield return null;
                yield return new WaitForEndOfFrame();
                Capture("Line");
            }
            while(order.Elapsed<9 && shop.Active==order) yield return null;
            OrderChecks.DestinationAim(shop,order.Destination);
            yield return new WaitForEndOfFrame();
            if(i<3 || i==6) Capture("Service"+i);
            yield return Press();
            Require(!hand.Held && shop.Completed==i+1 && order.Status==OrderStatus.Served,"delivery "+i);
            if(i<3 || i==6)
            {
                yield return new WaitForSeconds(.55f);
                yield return new WaitForEndOfFrame();
                Capture("Paid"+i);
            }
            Rack(hand,false,false);
            yield return new WaitForEndOfFrame();
            Require(shop.Guests.Count<=8 && FindObjectsByType<Customer>().Length==shop.Guests.Count+1,"guest cleanup");
            int carried=0;
            foreach(var g in shop.Guests) carried+=g.Grip.childCount;
            Require(carried==FindObjectsByType<Cup>().Length,"cup cleanup");
            if((i+1)%12==0) Report(i+1);
        }
        Require(shop.Expired==0 && shop.Sales==755000 && shop.Tips==75500,"totals");
        // Stop accepting arrivals, let all remaining patrons finish or time out, then check destruction.
        shop.interval=10000;
        float deadline=Time.time+310;
        while(shop.Guests.Count>0 && Time.time<deadline) yield return null;
        yield return new WaitForEndOfFrame();
        Require(shop.Guests.Count==0 && shop.Queue.Count==0 && shop.Active==null &&
            FindObjectsByType<Customer>().Length==1 && FindObjectsByType<Cup>().Length==0,"drain");
        Debug.Log("Orders endurance passed, only cashier remains");
        Application.Quit();
    }
}
#endif
