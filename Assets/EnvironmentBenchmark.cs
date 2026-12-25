#if SHOP_CHECK
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Unity.Profiling;

// Included only in the environment test build, and inactive without -shopCheck.
public class EnvironmentBenchmark : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod]
    static void StartIfRequested()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-shopCheck") >= 0)
            Camera.main.gameObject.AddComponent<EnvironmentBenchmark>();
    }

    IEnumerator Start()
    {
        yield return null;
        FindAnyObjectByType<PlayerController>().enabled=false;
        FindAnyObjectByType<PlayerInteraction>().enabled=false;
        FindAnyObjectByType<CupHandler>().customers.panel.GetComponentInParent<Canvas>().gameObject.SetActive(false);
        yield return View("Entrance");
        transform.position = new Vector3(-.45f, 1.65f, 1.68f);
        transform.LookAt(new Vector3(-.45f, 1.62f, 4.1f));
        yield return View("Workbench");
        transform.position = new Vector3(-4.4f, 1.52f, 3.04f);
        transform.LookAt(new Vector3(-4.4f, 1.46f, 4.03f));
        yield return View("Rack");
        transform.position = new Vector3(.1f, 1.65f, 1.4f);
        transform.LookAt(new Vector3(0, 1.12f, -4));
        yield return View("Dining");
        transform.position = new Vector3(-1.95f, 1.5f, -.04f);
        transform.LookAt(new Vector3(-3.76f, .98f, -.65f));
        yield return View("Table");
        Application.Quit();
    }

    IEnumerator View(string label)
    {
        // Warm up before sampling. Exclude image readback from frame timings.
        yield return new WaitForSecondsRealtime(1);
        using var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        using var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
        using var triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
        var intervals = new List<double>();
        double start = Time.realtimeSinceStartupAsDouble;
        double last = start;
        while (last - start < 5)
        {
            yield return null;
            double now = Time.realtimeSinceStartupAsDouble;
            intervals.Add((now - last) * 1000);
            last = now;
        }
        intervals.Sort();
        Debug.Log($"Render {label} draws={draws.LastValue} batches={batches.LastValue} triangles={triangles.LastValue}");
        Debug.Log($"BENCH {label} {intervals.Count/(last-start):F2} fps, p95 {intervals[(int)(intervals.Count*.95)]:F2} ms, slowest {intervals[intervals.Count-1]:F2} ms");
        yield return new WaitForEndOfFrame();
        var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        frame.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        File.WriteAllBytes(Path.Combine(Application.dataPath,"../../../Library/Environment"+label+".rgb"),frame.GetRawTextureData());
        Destroy(frame);
    }
}
#endif
