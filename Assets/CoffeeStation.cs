using UnityEngine;

public class CoffeeStation : MonoBehaviour
{
    public Ingredient ingredient;
    public Transform dock, nozzle, interaction;
    public Cup Occupant { get; private set; }
    MeshRenderer stream;
    public bool Pouring => stream && stream.enabled;
    public void ResetStation()
    {
        Occupant=null;
        stream.enabled=false;
    }

    public void Setup(Material material, Mesh cylinder)
    {
        stream = DrinkVisuals.Part(transform,"Stream",material,cylinder);
        Color tint = RecipeBook.Doses[ingredient].Color;
        if (ingredient == Ingredient.Milk) tint = new Color32(255,240,213,255);
        if (ingredient == Ingredient.Water) tint = new Color32(173,217,223,255);
        DrinkVisuals.Tint(stream,tint,new MaterialPropertyBlock());
    }

    public string Prompt(Cup held)
    {
        if (!Occupant)
        {
            string error = RecipeBook.Error(held,ingredient);
            return error == "" ? "E · Place cup" : error;
        }
        if (Occupant.Busy) return "Dispensing · Please wait";
        if (held) return "Station occupied";
        return RecipeBook.Error(Occupant,ingredient) == ""
            ? "E · Dispense " + RecipeBook.Doses[ingredient].Name + "   /   G · Take cup back"
            : "E · Pick up cup";
    }

    public bool Dock(Cup cup)
    {
        if (Occupant || !cup || cup.Location != CupLocation.Held || RecipeBook.Error(cup,ingredient) != "") return false;
        Occupant = cup;
        cup.MoveTo(CupLocation.Docked,dock,Vector3.zero);
        return true;
    }

    public Cup Retrieve()
    {
        if (!Occupant || Occupant.Busy) return null;
        var cup = Occupant;
        Occupant = null;
        return cup;
    }

    public void Advance(float seconds)
    {
        if (!Occupant || !Occupant.Busy) return;
        Occupant.Advance(seconds);
        stream.enabled = Occupant.Busy;
        if (!stream.enabled) return;
        Vector3 top = dock.position + Vector3.up*Occupant.Top;
        float gap = nozzle.position.y-top.y;
        if (ingredient == Ingredient.Ice)
        {
            stream.transform.position = Vector3.Lerp(nozzle.position,top,Occupant.Progress*4%1);
            stream.transform.localScale = new Vector3(.012f,.021f,.012f);
        }
        else
        {
            stream.transform.position = (top+nozzle.position)/2;
            stream.transform.localScale = new Vector3(.004f,gap,.004f);
        }
    }
}
