using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Events;
using System.Collections.Generic;
using static GameState;

public class GameHUD : MonoBehaviour
{
#if PLAYER_CHECK
    public static double setupMs,fontMs;
#endif
    GameManager game;
    CustomerManager shop;
    Font serif, sans;
    Sprite rounded, fade;
    RectTransform canvas,shade,active,summary,controls;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    int lastWidth,lastHeight;
    bool lastFullscreen;

    void LateUpdate()
    {
        if(!controls || (lastWidth==Screen.width && lastHeight==Screen.height &&
            lastFullscreen==Screen.fullScreen)) return;
        lastWidth=Screen.width;
        lastHeight=Screen.height;
        lastFullscreen=Screen.fullScreen;
        // A maximally tall window can extend below the taskbar by the title bar height.
        int workHeight=Screen.mainWindowDisplayInfo.workArea.height;
        int covered=lastFullscreen || workHeight<=0 ? 0 : Mathf.Max(0,lastHeight+40-workHeight);
        float scale=canvas.GetComponent<Canvas>().scaleFactor;
        controls.anchoredPosition=Vector2.up*(28+covered/scale);
    }
#endif
    Text clock,progress,totals;
    Image bar;
    readonly Dictionary<GameState,RectTransform> screens=new();
    readonly List<Text> figures=new();
    static readonly Color cream=Hex("#fff2d9"), gold=Hex("#eabb81"), espresso=Hex("#261913"),
        mocha=Hex("#38251c"), sage=Hex("#a8bf9e"), line=Hex("#73513b"), dark=Hex("#281d16");

    static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString(value,out var color);
        return color;
    }

    // A sliced sprite keeps corners round when a panel changes size.
    static Sprite MakeSprite(bool gradient)
    {
        int width=gradient?256:64, height=gradient?1:64;
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
        texture.wrapMode=TextureWrapMode.Clamp;
        for(int x=0;x<width;x++)
        for(int y=0;y<height;y++)
        {
            float alpha=gradient ? Mathf.Lerp(.94f,.08f,x/255f)
                : Mathf.Clamp01(31.5f-Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f)));
            texture.SetPixel(x,y,new Color(1,1,1,alpha));
        }
        texture.Apply(false,true);
        return Sprite.Create(texture,new Rect(0,0,width,height),Vector2.one*.5f,100,0,
            SpriteMeshType.FullRect,gradient?Vector4.zero:Vector4.one*31);
    }

    static void Anchor(RectTransform rect,float x,float y)
    {
        rect.anchorMin=rect.anchorMax=new Vector2(x,y);
    }

    void Round(Image image,float radius)
    {
        image.sprite=rounded;
        image.type=Image.Type.Sliced;
        image.pixelsPerUnitMultiplier=31/radius;
    }

    RectTransform Box(Transform parent,string name,float w,float h,float x,float y,Color color,float radius=10)
    {
        var rect=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.sizeDelta=new Vector2(w,h);
        rect.anchoredPosition=new Vector2(x,y);
        var image=rect.GetComponent<Image>();
        image.color=color;
        image.raycastTarget=false;
        if(radius>0) Round(image,radius);
        return rect;
    }

    Text Label(RectTransform parent,string value,float x,float y,float w,float h,int size,
        bool heading=false,bool bold=false,TextAnchor align=TextAnchor.MiddleCenter,Color? tint=null)
    {
        var text=new GameObject("Label",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
        var rect=text.rectTransform;
        rect.SetParent(parent,false);
        rect.sizeDelta=new Vector2(w,h);
        rect.anchoredPosition=new Vector2(x,y);
        text.font=heading?serif:sans;
        text.fontStyle=heading || bold?FontStyle.Bold:FontStyle.Normal;
        text.fontSize=size;
        text.color=tint??cream;
        text.alignment=align;
        text.raycastTarget=false;
        text.text=value;
        return text;
    }

    RectTransform Card(GameState state,float width,float height,string title)
    {
        var panel=Box(shade,state.ToString(),width,height,0,0,line,24);
        var inside=Box(panel,"Interior",width-2,height-2,0,0,mocha,23);
        if(title!="") Label(inside,title,0,height/2-57,width-76,64,42,true,false,TextAnchor.MiddleLeft);
        screens.Add(state,panel);
        panel.gameObject.SetActive(false);
        return inside;
    }

    void Action(RectTransform parent,string name,float y,UnityAction callback,bool primary=false,
        float width=392,float x=0,bool centered=false)
    {
        var rect=Box(parent,name,width,44,x,y,line,10);
        var image=rect.GetComponent<Image>();
        image.raycastTarget=true;
        var face=Box(rect,"Fill",width-2,42,0,0,Color.white,9);
        var button=rect.gameObject.AddComponent<Button>();
        button.targetGraphic=face.GetComponent<Image>();
        var colors=button.colors;
        colors.normalColor=primary?gold:name=="Exit Game"?mocha:Hex("#5a4030");
        colors.highlightedColor=primary?Hex("#f5d19e"):Hex("#75523c");
        colors.selectedColor=colors.highlightedColor;
        colors.pressedColor=primary?Hex("#cf975d"):espresso;
        colors.fadeDuration=.10f;
        button.colors=colors;
        Label(face,name=="Play"?"PLAY":name,0,0,width-34,40,15,false,true,
            centered?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft,primary?espresso:cream);
        button.onClick.AddListener(()=>{
            if(rect.gameObject.activeInHierarchy) callback();
        });
    }

    public void Setup(GameManager manager,Font fallback)
    {
        game=manager;
        shop=game.GetComponent<CustomerManager>();
#if PLAYER_CHECK
        double start=Time.realtimeSinceStartupAsDouble;
#endif
        serif=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman"},42);
        sans=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial"},16);
#if PLAYER_CHECK
        fontMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
#endif
        if(!serif) serif=fallback;
        if(!sans) sans=fallback;
        rounded=MakeSprite(false);
        fade=MakeSprite(true);
        canvas=new GameObject("Session HUD",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster)).GetComponent<RectTransform>();
        var ui=canvas.GetComponent<Canvas>();
        ui.renderMode=RenderMode.ScreenSpaceOverlay;
        ui.sortingOrder=20;
        Scale(ui);
        Scale(shop.panel.GetComponentInParent<Canvas>(true));
        if(!EventSystem.current) new GameObject("Menu input",typeof(EventSystem),typeof(InputSystemUIInputModule));
        MakeHud();
        shade=Box(canvas,"Backdrop",0,0,0,0,espresso,0);
        shade.anchorMin=Vector2.zero;
        shade.anchorMax=Vector2.one;
        MakeMenus();
        MakeHelp();
        MakeBook();
        MakeResults(Victory);
        MakeResults(Failure);
    }

    static void Scale(Canvas owner)
    {
        if(!owner.TryGetComponent<CanvasScaler>(out var scaler)) scaler=owner.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);
        scaler.matchWidthOrHeight=.5f;
    }

    void MakeMenus()
    {
        var home=Card(Ready,448,450,"");
        Anchor(screens[Ready],0,.5f);
        screens[Ready].anchoredPosition=new Vector2(326,0);
        var cup=Box(home,"Cup",31,20,0,153,gold,8);
        cup.localRotation=Quaternion.Euler(0,0,8);
        Box(cup,"Handle",13,13,18,1,gold,6);
        Box(cup,"Opening",9,9,18,1,mocha,4);
        Box(cup,"Porcelain",27,16,0,0,mocha,6);
        Box(cup,"Saucer",43,2,2,-14,gold,1);
        Box(cup,"Steam",2,8,0,18,gold,1).localRotation=Quaternion.Euler(0,0,14);
        var brand=Label(home,"KAPEKOTO!",0,94,400,78,57,true);
        brand.rectTransform.localScale=new Vector3(.91f,1,1);
        var tagline=Label(home,DesktopSettings.Tagline,0,32,324,62,21,true,false,TextAnchor.MiddleCenter,gold);
        tagline.fontStyle=FontStyle.Italic;
        Action(home,"Play",-46,()=>game.Begin(!game.Practiced),true,344,0,true);
        Action(home,"How to Play",-100,game.HelpPage,false,344,0,true);
        Action(home,"Exit Game",-154,()=>game.Confirm(true),false,344,0,true);

        var pause=Card(Paused,470,344,"PAUSED");
        Action(pause,"Resume",45,game.Resume,true);
        Action(pause,"Restart",-9,()=>game.Begin(shop.Training));
        Action(pause,"Recipe Book",-63,game.ToggleBook);
        Action(pause,"Main Menu",-117,()=>game.Confirm(false));
        var trial=Card(TrialComplete,470,302,"Trial Complete!");
        Label(trial,"You successfully prepared and served an "+RecipeBook.Recipes[game.practiceRecipe].Name+".",
            0,32,392,66,16,false,false,TextAnchor.MiddleLeft);
        Action(trial,"Proceed to Game",-38,()=>game.Begin(false),true);
        Action(trial,"Try Again",-92,()=>game.Begin(true));
        Dialog(ConfirmExit,"Exit game?","Exit Game",game.Quit);
        Dialog(ConfirmHome,"Return to main menu?","Return to Main Menu",game.Home);
    }

    Text exitDetail;
    void Dialog(GameState state,string heading,string accept,UnityAction callback)
    {
        var dialog=Card(state,500,232,"");
        Label(dialog,heading,0,60,446,56,32,true);
        var info=Label(dialog,"Your current shift and its orders will be lost.",0,5,425,52,16);
        if(state==ConfirmExit) exitDetail=info;
        Action(dialog,"Cancel",-58,game.Cancel,false,145,-135,true);
        Action(dialog,accept,-58,callback,true,252,74,true);
    }

    void MakeHelp()
    {
        var help=Card(Help,850,474,"How to Play");
        Action(help,"Back",180,game.Home,false,88,341,true);
        Label(help,"Serve five cups in five minutes.",-124,113,526,44,17,false,false,TextAnchor.MiddleLeft,gold);
        Action(help,"Practice Trial",113,()=>game.Begin(true),false,144,313,true);
        string[] headings={"Look and move","Choose a cup","Prepare at the stations","Deliver the order"};
        string[] copy={
            "Use WASD and the mouse. Esc pauses the game. Press F11 to switch fullscreen.",
            "The cashier takes orders. Use E at the rack. Glass for dine-in, paper for takeout. Only Espresso uses a small cup.",
            "Press E to place, dispense and retrieve. G sets down or takes back a cup. J opens the recipe book.",
            "Press E to serve at the assigned table for dine-in or the pickup counter for takeout."};
        for(int i=0;i<4;i++)
        {
            var tile=Box(help,headings[i],380,127,i%2==0?-196:196,i<2?8:-131,dark,12);
            var number=Box(tile,"Step",26,26,-161,32,sage,13);
            Label(number,(i+1).ToString(),0,0,24,24,14,false,true,TextAnchor.MiddleCenter,espresso);
            Label(tile,headings[i],14,33,302,33,20,true,false,TextAnchor.MiddleLeft);
            Label(tile,copy[i],0,-17,342,76,15,false,false,TextAnchor.MiddleLeft);
        }
    }

    void MakeBook()
    {
        var book=Card(Book,850,524,"Recipe Book");
        Action(book,"Back to Pause",205,game.ToggleBook,false,153,310,true);
        for(int i=0;i<RecipeBook.Recipes.Length;i++)
        {
            var r=RecipeBook.Recipes[i];
            var tile=Box(book,r.Name,250,182,(i%3-1)*262,i<3?62:-132,dark,12);
            Label(tile,r.Name,0,59,214,35,22,true,false,TextAnchor.MiddleLeft);
            float total=0;
            for(int j=0;j<r.Steps.Length;j++)
            {
                var dose=RecipeBook.Doses[r.Steps[j]];
                total+=dose.Seconds;
                Label(tile,$"{j+1}.   {dose.Name}   ·   {dose.Seconds} s",0,1-23*j,212,23,15,false,false,TextAnchor.MiddleLeft);
            }
            Label(tile,(r.Small?"Small":"Regular")+" cup   ·   "+total+" s",0,31,212,24,14,false,true,TextAnchor.MiddleLeft,gold);
        }
    }

    void MakeResults(GameState state)
    {
        var card=Card(state,850,492,state==Victory?"You Win!":"You failed!");
        Label(card,state==Victory?"You reached your cup target.":"You did not reach the cup target.",0,131,772,35,17,false,false,TextAnchor.MiddleLeft);
        string[] names={"Cups served","Cups missed","Sales","Tips","Total earnings","Customer satisfaction"};
        for(int i=0;i<6;i++)
        {
            var cell=Box(card,names[i],250,88,(i%3-1)*262,i<3?57:-43,dark,12);
            Label(cell,names[i],0,18,220,30,15,false,true,TextAnchor.MiddleLeft);
            figures.Add(Label(cell,"",0,-12,220,40,25,false,true,TextAnchor.MiddleLeft,gold));
        }
        Action(card,"Play Again",-133,()=>game.Begin(false),true,774);
        Action(card,"Main Menu",-187,game.Home,false,774);
    }

    void MakeHud()
    {
        summary=Box(canvas,"Shift",296,101,164,-66,espresso,12);
        Anchor(summary,0,1);
        Label(summary,"KAPEKOTO!",-45,29,175,28,18,true,false,TextAnchor.MiddleLeft,gold);
        clock=Label(summary,"",79,29,110,27,16,false,true,TextAnchor.MiddleRight,gold);
        progress=Label(summary,"",0,5,266,22,14,false,true,TextAnchor.MiddleLeft);
        var track=Box(summary,"Goal",266,6,0,-11,mocha,3);
        bar=Box(track,"Served",266,6,0,0,sage,3).GetComponent<Image>();
        bar.rectTransform.pivot=new Vector2(0,.5f);
        bar.rectTransform.anchoredPosition=new Vector2(-133,0);
        totals=Label(summary,"",0,-30,266,24,13,false,false,TextAnchor.MiddleLeft);
        controls=Box(canvas,"Keys",523,31,0,28,espresso,9);
        Anchor(controls,.5f,0);
        Label(controls,"WASD   Move      E   Interact      G   Set down      J   Recipe Book      Esc   Pause",0,0,511,30,13,false,true,TextAnchor.MiddleCenter,sage);
        StylePanel(shop.panel,296);
        StylePanel(shop.hand.details,272);
    }

    void StylePanel(Text text,int width)
    {
        text.font=sans;
        text.fontSize=14;
        text.fontStyle=FontStyle.Normal;
        text.color=cream;
        text.supportRichText=true;
        var panel=(RectTransform)text.transform.parent;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        var label=text.rectTransform;
        label.anchorMin=Vector2.zero;
        label.anchorMax=Vector2.one;
        label.offsetMin=new Vector2(12,7);
        label.offsetMax=new Vector2(-12,-9);
        var image=panel.GetComponent<Image>();
        image.color=new Color(.15f,.095f,.07f,.95f);
        Round(image,11);
    }

    public void Objective(bool training,int count)
    {
        clock.text=training?"Practice":game.Clock;
        progress.text=training?"Serve one "+RecipeBook.Recipes[game.practiceRecipe].Name:"Cups served   "+count+" / "+game.target;
        bar.transform.parent.gameObject.SetActive(!training);
        totals.gameObject.SetActive(!training);
        if(!training)
        {
            bar.rectTransform.sizeDelta=new Vector2(266f*count/game.target,6);
            totals.text="Sales  "+GameManager.Money(shop.Sales)+"    ·    Tips  "+GameManager.Money(shop.Tips);
        }
        summary.sizeDelta=new Vector2(296,training?68:101);
        summary.anchoredPosition=new Vector2(164,training?-50:-66);
        clock.rectTransform.anchoredPosition=new Vector2(79,training?13:29);
        summary.GetChild(0).GetComponent<RectTransform>().anchoredPosition=new Vector2(-45,training?13:29);
        progress.rectTransform.anchoredPosition=new Vector2(0,training?-11:5);
        var orderPanel=(RectTransform)shop.panel.transform.parent;
        var offset=new Vector2(16,training?-92:-125);
        if(orderPanel.anchoredPosition!=offset) orderPanel.anchoredPosition=offset;
    }

    public void Hide()=>canvas.gameObject.SetActive(false);
    public void Play()
    {
        canvas.gameObject.SetActive(true);
        shade.gameObject.SetActive(false);
        summary.gameObject.SetActive(true);
        controls.gameObject.SetActive(true);
    }

    public void Show(GameState state)
    {
        canvas.gameObject.SetActive(true);
        summary.gameObject.SetActive(false);
        controls.gameObject.SetActive(false);
        if(active) active.gameObject.SetActive(false);
        active=screens[state];
        var overlay=shade.GetComponent<Image>();
        overlay.sprite=state==Ready?fade:null;
        overlay.color=state==Ready?espresso:new Color(.14f,.09f,.05f,.72f);
        if(state==ConfirmExit) exitDetail.text=game.HasSession?"The current shift and its orders will be lost.":"Close the shop and return to the desktop.";
        if(state==Victory || state==Failure)
        {
            var values=game.Statistics();
            values[1]=game.Missed+(game.Missed==1?" cup":" cups");
            for(int i=0;i<6;i++) figures[i+(state==Victory?0:6)].text=values[i];
        }
        active.gameObject.SetActive(true);
        shade.gameObject.SetActive(true);
    }

#if UNITY_EDITOR || PLAYER_CHECK
    public Button FindAction(string caption)
    {
        foreach(var button in active.GetComponentsInChildren<Button>())
            if(button.name==caption) return button;
        throw new System.InvalidOperationException("Missing action "+caption);
    }
#endif
}
