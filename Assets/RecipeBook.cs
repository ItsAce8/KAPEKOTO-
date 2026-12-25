using UnityEngine;
using System.Collections.Generic;
using static Ingredient;

public enum Ingredient { Espresso, Water, Milk, Foam, Ice, Chocolate }

public static class RecipeBook
{
    public const int Capacity = 8;

    public class Dose
    {
        public readonly string Name;
        public readonly int Volume;
        public readonly float Seconds, Fill;
        public readonly Color Color;
        public Dose(string name, int volume, float seconds, float fill, string hex)
        {
            Name = name;
            Volume = volume;
            Seconds = seconds;
            Fill = fill;
            ColorUtility.TryParseHtmlString(hex, out Color);
        }
    }

    public static readonly Dictionary<Ingredient, Dose> Doses = new()
    {
        // Display name, volume units, duration, settled fill, mixed color
        [Espresso] = new("Espresso", 2, 3, .39f, "#412218"),
        [Water] = new("Water", 3, 1, .92f, "#79503b"),
        [Milk] = new("Milk", 3, 2, .92f, "#c59262"),
        [Foam] = new("Milk foam", 1, 1, .94f, "#ffedd0"),
        [Ice] = new("Ice", 2, 1, .95f, "#c3e5eb"),
        [Chocolate] = new("Chocolate", 1, 1, .94f, "#73422f")
    };

    public class Recipe
    {
        public readonly string Name;
        public readonly Ingredient[] Steps;
        public bool Small => Steps.Length == 1;
        public Recipe(string name, params Ingredient[] steps)
        {
            Name = name;
            Steps = steps;
        }

        public bool MatchesStart(Cup cup)
        {
            if (cup.Small != Small || cup.Added.Count > Steps.Length) return false;
            for (int i = 0; i < cup.Added.Count; i++)
                if (Steps[i] != cup.Added[i]) return false;
            return true;
        }
    }

    public static readonly Recipe[] Recipes =
    {
        new("Espresso", Espresso),
        new("Americano", Espresso, Water),
        new("Latte", Espresso, Milk),
        new("Cappuccino", Espresso, Milk, Foam),
        new("Iced Coffee", Espresso, Water, Ice),
        new("Iced Mocha", Espresso, Milk, Chocolate, Ice)
    };

    public static string Error(Cup cup, Ingredient next)
    {
        if (!cup) return "Take a cup first";
        if (cup.Busy) return "Dispensing · Please wait";
        if (cup.Has(next)) return Doses[next].Name + " is already in this cup";
        if (cup.Small && next != Espresso) return "Use a regular cup for this drink";
        if (cup.Volume + Doses[next].Volume > Capacity) return "The cup would overflow";
        int index = cup.Added.Count;
        foreach (var recipe in Recipes)
            if (recipe.MatchesStart(cup) && index < recipe.Steps.Length && recipe.Steps[index] == next)
                return "";
        return "This ingredient does not follow the recipe";
    }
}
