#if PLAYER_CHECK
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static CoffeeChecks;

// Optional Windows verification. Use normal VSync and the same input path as the player.
public class CoffeeBenchmark : MonoBehaviour
{
    readonly List<float> frames = new(6000);
    CupHandler hand;
    bool measuring;
    bool capture;
    [RuntimeInitializeOnLoadMethod]
    static void Launch()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args,"-coffeeCheck")<0) return;
        var test=FindAnyObjectByType<CupHandler>().gameObject.AddComponent<CoffeeBenchmark>();
        test.capture = Array.IndexOf(args,"-coffeeViews")>=0;
    }

    void Update()
    {
        if (measuring) frames.Add(Time.unscaledDeltaTime*1000);
    }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
        yield return new WaitForEndOfFrame();
    }

    void View(string name)
    {
        if (!capture) return;
        var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
        File.WriteAllBytes(Path.Combine(Application.dataPath,"../../../Library/Coffee"+name+".rgb"),image.GetRawTextureData());
        Destroy(image);
    }

    IEnumerator Start()
    {
        yield return new WaitForEndOfFrame();
        hand=GetComponent<CupHandler>();
        Debug.Log($"READY coffee {Time.realtimeSinceStartupAsDouble:F2}s {Screen.currentResolution.refreshRateRatio.value:F1}Hz");
        Require(PlayerChecks.Verify(),"regression");
        Verify();
        yield return new WaitForSecondsRealtime(1);
        int cycles=0;
        foreach(bool paper in new[]{false,true})
        foreach(var recipe in RecipeBook.Recipes)
        {
            Rack(hand,recipe.Small,paper);
            yield return Press(Key.E);
            var cup=hand.Held;
            Require(cup && cup.Paper==paper && cup.Small==recipe.Small,"selection "+recipe.Name);
            foreach(var id in recipe.Steps)
            {
                var station=hand.stations[(int)id];
                Aim(hand,station.transform.position.x,3.08f,station.dock.position+new Vector3(.09f,.1f,0));
                yield return Press(Key.E);
                Require(station.Occupant==cup,"placement "+id);
                if (cycles==0)
                {
                    yield return Press(Key.G);
                    Require(hand.Held==cup,"undock");
                    yield return Press(Key.E);
                }
                yield return Press(Key.E);
                Require(cup.Busy && station.Pouring,"start "+id);
                double start=Time.realtimeSinceStartupAsDouble;
                measuring=true;
                bool sampled=false;
                while (cup.Busy)
                {
                    yield return new WaitForEndOfFrame();
                    if (!sampled && cup.Progress>.52f)
                    {
                        if(!paper) View("Pour"+id);
                        sampled=true;
                    }
                }
                measuring=false;
                Debug.Log($"timing {id} {Time.realtimeSinceStartupAsDouble-start:F3}s");
                Require(!station.Pouring && cup.Has(id),"finish "+id);
                if (id==recipe.Steps[^1]) View(recipe.Name+(paper?"Paper":"Glass"));
                yield return Press(Key.E);
                Require(hand.Held==cup,"pickup "+id);
            }
            Require(cup.RecipeName==recipe.Name,"drink");
            if (!paper) View("Held"+recipe.Name);
            Aim(hand,-1.55f,1.6f,new Vector3(-1.55f,0,2.6f));
            yield return Press(Key.G);
            Require(cup.Location==CupLocation.Placed,"place");
            yield return Press(Key.E);
            Require(hand.Held==cup && cup.RecipeName==recipe.Name,
                $"contents: held={hand.Held}, cup={cup.Location}, drink={cup.RecipeName}, captured={GetComponent<PlayerController>().Captured}");
            Bin(hand);
            yield return Press(Key.E);
            yield return null;
            Require(!hand.Held && !cup,"disposal");
            Debug.Log($"cycle {++cycles} {recipe.Name} paper={paper} live cups={FindObjectsByType<Cup>().Length}");
        }
        frames.Sort();
        double seconds=0;
        foreach(float frame in frames) seconds+=frame*.001;
        Debug.Log($"BENCH {frames.Count} pouring frames {seconds:F2}s {frames.Count/seconds:F2} fps p95={frames[(int)(frames.Count*.95f)]:F2}ms max={frames[^1]:F2}ms");
        Application.Quit();
    }
}
#endif
