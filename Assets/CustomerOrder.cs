using UnityEngine;

public enum OrderStatus { Preparing, Ready, Served, Expired }

public class CustomerOrder
{
    public readonly int Number;
    public readonly Customer Guest;
    public readonly RecipeBook.Recipe Recipe;
    public readonly int Price;
    public readonly int Destination; // -1 is pickup, 0 through 2 are tables.
    public bool Paper => Destination < 0;
    public OrderStatus Status;
    public double Elapsed;
    public const float Patience = 50, TipWindow = 20;

    public CustomerOrder(int number, Customer guest, RecipeBook.Recipe recipe, int destination)
    {
        Number=number;
        Guest=guest;
        Recipe=recipe;
        Destination=destination;
        // Store money as centavos, including the half-peso tips.
        Price=100*(recipe.Name switch {
            "Espresso"=>90, "Americano"=>110, "Latte"=>130,
            "Cappuccino"=>145, "Iced Coffee"=>125, "Iced Mocha"=>155,
            _=>throw new System.ArgumentException(recipe.Name)
        });
    }

    public int CompletedSteps(Cup cup)
    {
        if(!cup || cup.Small!=Recipe.Small || cup.Paper!=Paper) return 0;
        int count=0;
        while(count<Recipe.Steps.Length && count<cup.Added.Count &&
            Recipe.Steps[count]==cup.Added[count]) count++;
        return count;
    }

    public string Error(Cup cup, int location)
    {
        if(Status==OrderStatus.Served || Status==OrderStatus.Expired) return "Order closed";
        if(location!=Destination) return Paper ? "Takeout · Serve at pickup" : $"Deliver to Table {Destination+1:00}";
        if(!Guest || Guest.Order!=this || Guest.State!=(Paper?CustomerState.Pickup:CustomerState.Seated))
            return "Customer is still walking";
        if(!cup || cup.Busy || cup.Location!=CupLocation.Held) return "Hold a finished drink";
        if(cup.Added.Count==0) return "Cup is empty";
        if(cup.Paper!=Paper) return Paper?"Use a paper cup":"Use a glass";
        if(cup.Small!=Recipe.Small) return Recipe.Small?"Use a small cup":"Use a regular cup";
        if(!Recipe.MatchesStart(cup) || cup.Added.Count!=Recipe.Steps.Length || cup.RecipeName!=Recipe.Name)
            return "Still needed · "+Recipe.Name;
        int amount=0;
        foreach(var id in Recipe.Steps) amount+=RecipeBook.Doses[id].Volume;
        return cup.Volume==amount ? "" : "Incorrect quantity";
    }
}
