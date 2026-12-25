using UnityEngine;
using UnityEngine.UI;

// Owns the player's single hand. All targeting and input comes from PlayerInteraction.
public class CupHandler : MonoBehaviour
{
    public CustomerManager customers;
    public GameObject smallGlass, regularGlass, smallPaper, regularPaper;
    public Transform rack, bin, eyes;
    public CoffeeStation[] stations;
    public Material drinkMaterial;
    public Mesh cube, cylinder;
    public Text details;
    public Cup Held { get; private set; }
    public Cup Selected { get; private set; }
    public Cup RecipeCup { get; private set; }
    static readonly Vector3 Hand = new(.23f,-.28f,.49f);
    string notice;
    float expires;
    Cup lastCup;
    int lastCount = -1, lastPercent = -1;
    bool lastBusy;

    void Awake()
    {
        foreach (var station in stations) station.Setup(drinkMaterial,cylinder);
    }

    public void Advance(float seconds)
    {
        foreach (var station in stations)
        {
            bool pouring=station.Pouring;
            station.Advance(seconds);
            if(pouring && !station.Pouring && Selected==station.Occupant)
                Notify(RecipeBook.Doses[station.ingredient].Name+" added · E to retrieve");
        }
    }

    public void ResetCups()
    {
        foreach(var station in stations) station.ResetStation();
        foreach(var cup in FindObjectsByType<Cup>())
        {
            cup.gameObject.SetActive(false);
            Destroy(cup.gameObject);
        }
        Held=Selected=RecipeCup=lastCup=null;
        expires=0;
        UpdatePanel();
    }

    void Take(Cup cup)
    {
        Held = RecipeCup = cup;
        cup.MoveTo(CupLocation.Held,eyes,Hand);
    }

    void KeepCupInView()
    {
        // Pull the view model inward only when a wall would hide it.
        Vector3 direction = eyes.TransformDirection(Hand.normalized);
        float fraction = 1;
        if (Physics.SphereCast(eyes.position, Held.Radius, direction, out var hit, Hand.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            fraction = Mathf.Clamp((hit.distance-.005f)/Hand.magnitude,.28f,1);
        Held.transform.localPosition = Hand*fraction;
        Held.transform.localScale = Vector3.one*fraction;
    }

    public void Notify(string text)
    {
        notice = text;
        expires = Time.time + 1.45f;
    }

    string Rack(RaycastHit hit, bool use)
    {
        if (Held) return "Hands full · G to set down your cup";
        var point = rack.InverseTransformPoint(hit.point);
        bool paper = point.x > 0;
        bool small = point.y > .305f;
        if (use)
        {
            var prefab = paper ? (small ? smallPaper : regularPaper) : (small ? smallGlass : regularGlass);
            var cup = Instantiate(prefab).AddComponent<Cup>();
            cup.Initialize(small,paper,drinkMaterial,cube,cylinder);
            Take(cup);
            Notify(cup.Vessel+" selected");
        }
        return "E · Take " + (small ? "espresso" : "regular") + (paper ? " paper cup" : " glass");
    }

    bool CanPlace(RaycastHit hit, out Vector3 p)
    {
        p = hit.point;
        if (!Held || !hit.collider || hit.normal.y < .9f) return false;
        var surface = hit.collider.name;
        var bounds = hit.collider.bounds;
        float radius = Held.Radius;
        if (surface == "Tabletop")
        {
            var offset = p - bounds.center;
            if (Mathf.Abs(offset.x) > .36f-radius || Mathf.Abs(offset.z) > .36f-radius) return false;
            var plant = hit.transform.parent.Find("Plant");
            if (plant && Vector3.Distance(plant.position,p) < .1f+radius) return false;
            var coaster = hit.transform.parent.Find("Coaster");
            if (coaster)
            {
                Vector3 delta = p-coaster.position;
                delta.y = 0;
                if (delta.magnitude <= .113f-radius) p.y = coaster.position.y+.006f;
                else if (delta.magnitude < .113f+radius) return false;
            }
        }
        else if (surface != "Floor" && surface != "Front counter" && surface != "Workbench"
            && surface != "Serving counter" && surface != "Entry path" && surface != "Threshold") return false;

        if (surface == "Floor")
        {
            // The rug sits above the continuous floor collider.
            if (Mathf.Abs(p.x+3.68f)<1.225f && Mathf.Abs(p.z+2.95f)<.845f) p.y=.016f;
            if (Mathf.Abs(p.x)<.75f && p.z < -4.8f) return false;
        }
        if (p.x-radius < bounds.min.x || p.x+radius > bounds.max.x ||
            p.z-radius < bounds.min.z || p.z+radius > bounds.max.z) return false;
        // Exclude the supporting surface, but include the player, other cups and equipment.
        return !Physics.CheckBox(p+Vector3.up*(Held.Height/2+.002f),
            new Vector3(radius,Held.Height/2,radius),Quaternion.identity,~0,QueryTriggerInteraction.Collide);
    }

    string Station(CoffeeStation station, bool use, bool back)
    {
        var cup = station.Occupant;
        if (cup && !Held && !cup.Busy)
        {
            if (back || (use && RecipeBook.Error(cup,station.ingredient) != ""))
            {
                Take(station.Retrieve());
                Notify(cup.RecipeName ?? "Cup retrieved");
            }
            else if (use && cup.Begin(station.ingredient))
            {
                RecipeCup = cup;
                station.Advance(0);
            }
        }
        else if (use && Held && station.Dock(Held))
        {
            Held = null;
            Notify("Cup placed · E to dispense");
        }
        return station.Prompt(Held);
    }

    public string Handle(RaycastHit hit, InteractionTarget target, bool use, bool back)
    {
        if (use || back) expires = 0;
        var loose = hit.collider ? hit.collider.GetComponent<Cup>() : null;
        var person = hit.collider ? hit.collider.GetComponent<Customer>() : null;
        var station = target ? target.GetComponent<CoffeeStation>() : null;
        bool place = CanPlace(hit,out Vector3 position);
        string message = target ? target.Prompt : "";
        if (back && Held)
        {
            if (!place) Notify("Aim at a clear counter, table or floor");
            else
            {
                Held.MoveTo(CupLocation.Placed,null,position);
                Held = null;
                Notify("Cup set down");
            }
        }
        else if (station) message = Station(station,use,back);
        else if (loose && loose.Location == CupLocation.Placed)
        {
            message = Held ? "Hands full" : "E · Pick up cup";
            if (use && !Held) Take(loose);
        }
        else if (target && target.transform == rack) message = Rack(hit,use);
        else if (target && target.transform == bin)
        {
            message = Held ? "E · Discard cup" : "Trash bin · Hold a cup to discard it";
            if (use && Held)
            {
                Held.Discard();
                Held = RecipeCup = null;
                Notify("Cup discarded");
            }
        }
        else if (customers && customers.Destination(target,Held,out int location))
        {
            message = Held ? "E · Serve " + customers.Location(location) : "Hold a finished drink to serve";
            if (use)
            {
                bool accepted = customers.Serve(Held,location,out string feedback);
                if (accepted) Held = RecipeCup = null;
                Notify(feedback);
            }
        }
        else if (customers && (person || (target && target.label=="Order counter")))
        {
            var order=customers.Active;
            bool counter=!person || person.transform.parent==customers.cashierPoint;
            bool review=order!=null && (counter || person==order.Guest);
            message=counter ? (review?"E · Review order":"Order counter · Waiting for a customer")
                : (review?"E · Ask about order":"E · Greet customer");
            if(use) Notify(review ? "1× "+order.Recipe.Name+(order.Paper?" · takeout cup":" · dine-in glass")
                : counter?"Waiting for the next customer":"Welcome to KAPEKOTO!");
        }
        else if (place) message = "G · Set down cup";
        Selected = Held ? Held : station ? station.Occupant : loose;
        if (Held) KeepCupInView();
        UpdatePanel();
        return Time.time < expires ? notice : message;
    }

    void UpdatePanel()
    {
        var cup = Selected;
        details.transform.parent.gameObject.SetActive(cup);
        if (!cup) { lastCup = null; return; }
        int percent = (int)(cup.Progress*100);
        if (lastCup==cup && lastCount==cup.Added.Count && lastPercent==percent && lastBusy==cup.Busy) return;
        lastCup=cup;
        lastCount=cup.Added.Count;
        lastPercent=percent;
        lastBusy=cup.Busy;
        string status = cup.RecipeName == null ? "Next: " + cup.Next : cup.RecipeName + " · Complete";
        if (cup.RecipeName != null && cup.Next != "") status = cup.RecipeName + " · Optional: " + cup.Next;
        if (cup.Pending is Ingredient id)
        {
            float timeLeft = RecipeBook.Doses[id].Seconds * (1-cup.Progress);
            status = $"Adding {RecipeBook.Doses[id].Name} · {percent}% · {timeLeft:F1} s";
        }
        details.text = cup.Vessel + "   " + cup.Volume + "/" + RecipeBook.Capacity + "\n" +
            (cup.Contents == "" ? "No ingredients" : cup.Contents) + "\n" + status;
        ((RectTransform)details.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Ceil(details.preferredHeight)+26);
    }
}
