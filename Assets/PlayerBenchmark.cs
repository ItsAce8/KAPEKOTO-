#if PLAYER_CHECK
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

// Opt-in diagnostics for Windows test builds only.
public class PlayerBenchmark : MonoBehaviour
{
    PlayerController player;
    bool trace;
    bool observe;

    [RuntimeInitializeOnLoadMethod]
    static void StartIfRequested()
    {
        var args = Environment.GetCommandLineArgs();
        bool trace = Array.IndexOf(args, "-traceControls") >= 0;
        bool observe = Array.IndexOf(args, "-frameStats") >= 0;
        if (!observe && !trace && Array.IndexOf(args, "-playerCheck") < 0) return;
        var player = FindAnyObjectByType<PlayerController>();
        var test = player.gameObject.AddComponent<PlayerBenchmark>();
        test.player = player;
        test.trace = trace;
        test.observe = observe;
    }

    void OnApplicationFocus(bool focus) => Debug.Log($"FOCUS {focus}");

    IEnumerator Start()
    {
        if (observe)
        {
            // Read-only sampling during ordinary keyboard and mouse play.
            var game=GetComponent<GameManager>();
            yield return null;
            while (true)
            {
                var state=game.State;
                double first=Time.realtimeSinceStartupAsDouble, previous=first;
                int count=0, slow=0;
                double longest=0;
                do
                {
                    yield return null;
                    double now=Time.realtimeSinceStartupAsDouble;
                    double ms=(now-previous)*1000;
                    longest=Math.Max(longest,ms);
                    if(ms>33.4) slow++;
                    previous=now;
                    count++;
                } while (state==game.State && previous-first<10);
                Debug.Log($"Play sample {state} seconds={previous-first:F3} frames={count} maxMs={longest:F2} slow={slow} customers={FindObjectsByType<Customer>().Length} cups={FindObjectsByType<Cup>().Length}");
            }
        }
        Application.runInBackground = true;
        double start = Time.realtimeSinceStartupAsDouble;
        yield return new WaitForEndOfFrame();
        Debug.Log($"READY {Time.realtimeSinceStartupAsDouble:F3}s, input {Keyboard.current} {Mouse.current}, display {Screen.currentResolution.refreshRateRatio.value:F1} Hz");
        if (trace)
        {
            var label = FindAnyObjectByType<Text>(FindObjectsInactive.Include);
            var door = FindAnyObjectByType<DoorController>();
            while (Time.realtimeSinceStartupAsDouble - start < 75)
            {
                Debug.Log($"TRACE {transform.position:F3} yaw={transform.eulerAngles.y:F1} pitch={Camera.main.transform.localEulerAngles.x:F1} {Cursor.lockState} visible={Cursor.visible} door={door.Opening} prompt={label.text}");
                yield return new WaitForSecondsRealtime(.1f);
            }
            Application.Quit();
            yield break;
        }
        if (!PlayerChecks.Verify() || !player.Captured)
        {
            Debug.LogError("Player test failed or window lacks focus");
            Application.Quit(1);
            yield break;
        }
        yield return null;
        foreach (int fps in new[]{60,30})
        {
            // The laptop may switch to 40 Hz on battery. Test update rates independently.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;
            yield return new WaitForSecondsRealtime(1);
            var frames = new List<double>();
            double last = Time.realtimeSinceStartupAsDouble;
            double begin = last;
            float distance = 0;
            float elapsed = 0;
            float turning = 0;
            float yaw = transform.eulerAngles.y;
            var previous = transform.position;
            while (last - begin < 8)
            {
                double phase = (last - begin) % 1;
                Key key = phase < .5 ? Key.W : Key.S;
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
                float turn = phase % .5 < .25 ? 1 : -1;
                InputSystem.QueueDeltaStateEvent(Mouse.current.delta, new Vector2(240*turn/fps,90*turn/fps));
                yield return null;
                var displacement = transform.position - previous;
                displacement.y = 0;
                distance += displacement.magnitude;
                turning += Mathf.Abs(Mathf.DeltaAngle(yaw, transform.eulerAngles.y));
                yaw = transform.eulerAngles.y;
                elapsed += Time.deltaTime;
                previous = transform.position;
                double now = Time.realtimeSinceStartupAsDouble;
                frames.Add(1000*(now-last));
                last = now;
            }
            InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());
            yield return null;
            frames.Sort();
            Debug.Log($"BENCH {fps} target, {frames.Count/(last-begin):F2} fps, speed={distance/elapsed:F3}, yaw travel={turning:F1}, p95={frames[(int)(frames.Count*.95)]:F2}ms, max={frames[frames.Count-1]:F2}ms");
        }
        Application.Quit();
    }
}
#endif
