using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static GameState;

public enum GameState { Ready, Practice, TrialComplete, Challenge, Paused, Book, Victory, Failure, Help, ConfirmHome, ConfirmExit }

[DefaultExecutionOrder(-50)]
public class GameManager : MonoBehaviour
{
    [Min(1)] public int duration=300, target=5;
    [Range(0,5)] public int practiceRecipe=1;
    public GameState State { get; private set; }
    public bool Playing => State==Practice || State==Challenge;
    public bool HasSession => Playing || State==Paused || State==Book ||
        (State==ConfirmExit && returnTo!=Ready);
#if UNITY_EDITOR || PLAYER_CHECK
    public bool Legacy { get; private set; }
#else
    public bool Legacy => false;
#endif
    public double Remaining { get; private set; }
    public int Missed => shop.Expired+(shop.Active==null?0:1);
    public int Satisfaction => shop.Completed+Missed==0?0:
        (int)Math.Floor(100.0*shop.Completed/(shop.Completed+Missed)+.5);
    public bool Practiced => PlayerPrefs.GetInt(key,0)==1;
    public GameHUD Hud { get; private set; }
    public string Clock
    {
        get
        {
            int seconds=(int)Math.Ceiling(Remaining);
            return $"{seconds/60:00}:{seconds%60:00}";
        }
    }
    string key="kapekoto.practiceComplete";
    PlayerController player;
    CustomerManager shop;
    GameObject interactionHud;
    double previous;
    GameState beforePause, returnTo;
    bool quitting;
    int lastSecond=-1,lastCount=-1;
#if UNITY_EDITOR || PLAYER_CHECK
    bool diagnostic;
#endif

    void Awake()
    {
        player=GetComponent<PlayerController>();
        shop=GetComponent<CustomerManager>();
#if UNITY_EDITOR || PLAYER_CHECK
        var args=Environment.GetCommandLineArgs();
        Legacy=Array.Exists(args,a=>a=="-playerCheck" || a=="-orderCheck" || a=="-coffeeCheck" || a=="-shopCheck");
#if UNITY_EDITOR
        Legacy|=Application.isBatchMode;
#endif
        diagnostic=Legacy || Array.Exists(args,a=>a=="-uiProbe" || a=="-uiCheck" || a=="-shiftCheck" ||
            a=="-shiftReturn" || a=="-traceControls" || a=="-endurance");
        if(diagnostic) key+=".diagnostic";
#endif
    }

    void Start()
    {
        interactionHud=shop.panel.GetComponentInParent<Canvas>(true).gameObject;
        Hud=gameObject.AddComponent<GameHUD>();
#if PLAYER_CHECK
        double setupStart=Time.realtimeSinceStartupAsDouble;
#endif
        Hud.Setup(this,shop.panel.font);
#if PLAYER_CHECK
        GameHUD.setupMs=(Time.realtimeSinceStartupAsDouble-setupStart)*1000;
#endif
        Application.wantsToQuit+=AllowClose;
        if(Legacy) { Hud.Hide(); return; }
        Home();
    }

    void Clear(bool training)
    {
        shop.hand.ResetCups();
        shop.ResetSession(training);
        player.ResetPose();
        Remaining=training?0:duration;
        lastSecond=lastCount=-1;
    }

    public void Home()
    {
        State=Ready;
        Clear(false);
        ScreenFor(Ready);
    }

    public void Begin(bool training)
    {
        if(Playing) return;
        Clear(training);
        beforePause=training?Practice:Challenge;
        Resume();
    }

    public void Resume()
    {
        if(Playing) return;
        State=beforePause;
        player.SetCapture(true);
        interactionHud.SetActive(true);
        Hud.Play();
        lastSecond=-1;
        Refresh();
        // The frame timestamp can precede the first menu render by hundreds of milliseconds.
        previous=Time.realtimeSinceStartupAsDouble;
    }

    void ScreenFor(GameState state)
    {
        State=state;
        player.SetCapture(false);
        interactionHud.SetActive(false);
        Hud.Show(state);
    }

    public void Pause()
    {
        if(!Playing) return;
        beforePause=State;
        ScreenFor(Paused);
    }

    void OnDestroy()=>Application.wantsToQuit-=AllowClose;

    bool AllowClose()
    {
        if(quitting || Legacy || !Hud || State==Ready || State==Help || State==Victory ||
            State==Failure || State==TrialComplete) return true;
        if(State!=ConfirmExit) Confirm(true);
        return false;
    }

    public void HelpPage()=>ScreenFor(Help);

    public void Confirm(bool exit)
    {
        if(Playing) Pause();
        if(State==ConfirmHome || State==ConfirmExit) return;
        returnTo=State;
        ScreenFor(exit?ConfirmExit:ConfirmHome);
    }

    public void Cancel()=>ScreenFor(returnTo);
    public void Quit()
    {
        if(State!=ConfirmExit) return;
        quitting=true;
        Application.Quit();
    }

    public void ToggleBook()
    {
        if(Playing) Pause();
        if(State==Paused) ScreenFor(Book);
        else if(State==Book) ScreenFor(Paused);
    }

    void OnApplicationFocus(bool focused)
    {
        if(!focused && !Legacy && Hud) Pause();
    }

    void Update()
    {
        if(Legacy) return;
        var keyboard=Keyboard.current;
        if(Playing)
        {
            double now=Time.realtimeSinceStartupAsDouble;
            Advance(Math.Max(0,now-previous));
            previous=now;
        }
        if(keyboard==null) return;
        if(keyboard.escapeKey.wasPressedThisFrame)
        {
            if(State==ConfirmHome || State==ConfirmExit) Cancel();
            else if(State==Help) Home();
            else if(State==Book) ToggleBook();
            else Pause();
        }
        else if(keyboard.jKey.wasPressedThisFrame) ToggleBook();
    }

#if UNITY_EDITOR || PLAYER_CHECK
    public
#endif
    void Advance(double seconds)
    {
        if(!Playing) return;
        if(State==Challenge)
        {
            Remaining=Math.Max(0,Remaining-seconds);
            if(Remaining<=1e-9)
            {
                Remaining=0;
                ScreenFor(shop.Completed>=target?Victory:Failure);
                return;
            }
        }
        // Small simulation steps keep door and waypoint checks safe after a slow frame.
        while(seconds>0)
        {
            double step=Math.Min(.05,seconds);
            shop.hand.Advance((float)step);
            shop.Tick((float)step);
            shop.door.Swing((float)step);
            seconds-=step;
        }
        Refresh();
    }

    void Refresh()
    {
        int second=(int)Math.Ceiling(Remaining);
        if(lastSecond==second && lastCount==shop.Completed) return;
        lastSecond=second;
        lastCount=shop.Completed;
        Hud.Objective(shop.Training,shop.Completed);
    }

    public void CheckDelivery()
    {
        if(State==Practice && shop.Guests.Count==1 && shop.Guests[0].State==CustomerState.Drinking)
        {
            PlayerPrefs.SetInt(key,1);
            PlayerPrefs.Save();
            ScreenFor(TrialComplete);
        }
        else if(State==Challenge && shop.Completed>=target) ScreenFor(Victory);
        else if(Playing) Refresh();
    }

    public string[] Statistics()
    {
        return new[]{ $"{shop.Completed} / {target}", Missed.ToString(), Money(shop.Sales),
            Money(shop.Tips), Money(shop.Sales+shop.Tips), Satisfaction+"%" };
    }

    public static string Money(int cents)=>"₱"+(cents/100m).ToString("N2",System.Globalization.CultureInfo.InvariantCulture);

#if UNITY_EDITOR || PLAYER_CHECK
    public void TestPreference(bool reset)
    {
        if(!diagnostic) throw new InvalidOperationException();
        if(reset) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
        Legacy=false;
    }
#endif
}
