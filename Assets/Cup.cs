using System.Collections.Generic;
using UnityEngine;

public enum CupLocation { Held, Docked, Placed, Served, Disposed }

public class Cup : MonoBehaviour
{
    readonly List<Ingredient> ingredients = new(4);
    public IReadOnlyList<Ingredient> Added => ingredients;
    public CupLocation Location { get; private set; }
    public bool Small { get; private set; }
    public bool Paper { get; private set; }
    public float Radius => Small ? .049f : .065f;
    public float Height => Small ? .089f : .15f;
    public float Inside => Small ? .009f : .012f;
    public int Volume { get; private set; }
    public string Contents { get; private set; } = "";
    public string Vessel => (Small ? "Small" : "Regular") + (Paper ? " paper cup" : " glass");
    public Ingredient? Pending { get; private set; }
    public bool Busy => Pending.HasValue;
    public float Progress { get; private set; }
    public float Fill { get; private set; }
    public float Top => Inside + (Height - Inside) * Fill;
    public string RecipeName { get; private set; }
    public string Next { get; private set; }
    public bool Has(Ingredient item) => ingredients.Contains(item);
    DrinkVisuals visuals;
    BoxCollider hitbox;
    double elapsed;

    public void Initialize(bool small, bool paper, Material material, Mesh cube, Mesh cylinder)
    {
        Small = small;
        Paper = paper;
        hitbox = gameObject.AddComponent<BoxCollider>();
        hitbox.isTrigger = true;
        hitbox.center = Vector3.up * Height / 2;
        hitbox.size = new Vector3(Radius * 2, Height, Radius * 2);
        visuals = gameObject.AddComponent<DrinkVisuals>();
        visuals.Initialize(this, material, cube, cylinder);
        Describe();
    }

    public void MoveTo(CupLocation location, Transform parent, Vector3 position)
    {
        if (Busy || Location == CupLocation.Disposed || Location == CupLocation.Served) return;
        Location = location;
        hitbox.enabled = location == CupLocation.Docked || location == CupLocation.Placed;
        transform.SetParent(parent, false);
        transform.localScale = Vector3.one;
        transform.localPosition = position;
        transform.localRotation = location == CupLocation.Held
            ? Quaternion.AngleAxis(.1f * Mathf.Rad2Deg, Vector3.right) *
              Quaternion.AngleAxis(-.12f * Mathf.Rad2Deg, Vector3.forward)
            : Quaternion.identity;
        // The next input frame can arrive before the next fixed physics tick.
        if (hitbox.enabled) Physics.SyncTransforms();
    }

    public bool Begin(Ingredient item)
    {
        if (Location != CupLocation.Docked || RecipeBook.Error(this, item) != "") return false;
        Pending = item;
        RecipeName = null;
        elapsed = 0;
        Progress = 0;
        return true;
    }

    public void Advance(float seconds)
    {
        if (!Busy || seconds <= 0) return;
        var item = Pending.Value;
        var dose = RecipeBook.Doses[item];
        elapsed += seconds;
        Progress = Mathf.Clamp01((float)(elapsed / dose.Seconds));
        float from = ingredients.Count == 0 ? 0 : RecipeBook.Doses[ingredients[^1]].Fill;
        Fill = Mathf.Lerp(from, Small ? .92f : dose.Fill, Progress);
        if (Progress >= 1)
        {
            ingredients.Add(item);
            Volume += dose.Volume;
            Contents += (ingredients.Count > 1 ? " · " : "") + dose.Name;
            Pending = null;
            Describe();
        }
        visuals.Refresh();
    }

    void Describe()
    {
        RecipeName = null;
        Next = "";
        var choices = new HashSet<Ingredient>();
        foreach (var recipe in RecipeBook.Recipes)
        {
            if (!recipe.MatchesStart(this)) continue;
            if (recipe.Steps.Length == ingredients.Count) RecipeName = recipe.Name;
            else
            {
                var next = recipe.Steps[ingredients.Count];
                if (choices.Add(next))
                    Next += (Next == "" ? "" : " or ") + RecipeBook.Doses[next].Name;
            }
        }
    }

    public void Discard()
    {
        if (Location != CupLocation.Held) return;
        Location = CupLocation.Disposed;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
