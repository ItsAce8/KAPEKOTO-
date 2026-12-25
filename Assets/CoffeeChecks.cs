#if UNITY_EDITOR || PLAYER_CHECK
using UnityEngine;
using static Ingredient;

// Use the live scene, camera ray and interaction path. Advance time explicitly for fast regression tests.
public static class CoffeeChecks
{
    public static void Require(bool condition, string message)
    {
        if (!condition) throw new System.InvalidOperationException("Coffee check: " + message);
    }

    public static void Aim(CupHandler hand, float x, float z, Vector3 point)
    {
        var body=hand.GetComponent<CharacterController>();
        body.enabled=false;
        hand.transform.position=new Vector3(x,0,z);
        body.enabled=true;
        var rotation=Quaternion.LookRotation(point-hand.eyes.position).eulerAngles;
        var delta=new Vector2(Mathf.DeltaAngle(hand.transform.eulerAngles.y,rotation.y),
            -Mathf.DeltaAngle(hand.eyes.localEulerAngles.x,rotation.x));
        hand.GetComponent<PlayerController>().Look(delta/(.0022f*Mathf.Rad2Deg));
        Physics.SyncTransforms();
    }

    public static void Rack(CupHandler hand, bool small, bool paper)
    {
        var point=hand.rack.TransformPoint(paper ? .285f : -.285f,small ? .48f : .2f,-.17f);
        Aim(hand,-4.45f,2.88f,point);
    }

    public static void Bin(CupHandler hand) => Aim(hand,-4,2.7f,hand.bin.position+Vector3.up*.55f);

    public static void Verify()
    {
        var hand=Object.FindAnyObjectByType<CupHandler>();
        var input=hand.GetComponent<PlayerInteraction>();
        void E() => input.Interact(true,false);
        void G() => input.Interact(false,true);
        int recipes=0;
        foreach (bool paper in new[]{false,true})
        foreach (var recipe in RecipeBook.Recipes)
        {
            Rack(hand,recipe.Small,paper);
            E();
            var cup=hand.Held;
            Require(cup && cup.Small==recipe.Small && cup.Paper==paper,"rack " + recipe.Name);
            E();
            Require(cup==hand.Held,"hands full");
            Aim(hand,-1.55f,1.6f,new Vector3(-1.55f,0,2.6f));
            G();
            Require(!hand.Held && cup.Location==CupLocation.Placed,"floor placement");
            Physics.SyncTransforms();
            E();
            Require(hand.Held==cup,"loose retrieval");
            foreach (var station in hand.stations)
            {
                float gap=station.nozzle.position.y-station.dock.position.y;
                Require(gap>cup.Height && (station.nozzle.position-station.dock.position-Vector3.up*gap).magnitude<.001f,"alignment");
                Require(!Physics.CheckBox(station.dock.position+Vector3.up*cup.Height/2,
                    new Vector3(cup.Radius,cup.Height/2-.001f,cup.Radius)),"dock clearance");
                if (station.ingredient==Espresso) continue;
                Aim(hand,station.transform.position.x,2.5f,station.interaction.position);
                E();
                Require(hand.Held==cup && !station.Occupant,"invalid first dose");
            }
            int count=0;
            foreach(var id in recipe.Steps)
            {
                var s=hand.stations[(int)id];
                Aim(hand,s.transform.position.x,2.5f,s.interaction.position);
                E();
                Require(!hand.Held && s.Occupant==cup && cup.transform.position==s.dock.position,"dock "+id);
                G();
                Require(hand.Held==cup && !s.Occupant,"G retrieval");
                E(); E(); E(); G();
                Require(s.Pouring && !hand.Held && cup.Busy,"locked "+id);
                float half=RecipeBook.Doses[id].Seconds/2;
                float before=cup.Fill;
                hand.Advance(half);
                Require(cup.Progress==.5f && cup.Added.Count==count && cup.Fill>before,"half fill "+id);
                hand.Advance(0);
                Require(cup.Progress==.5f,"interrupted");
                hand.Advance(half);
                hand.Advance(1);
                Require(!s.Pouring && !cup.Busy && cup.Added.Count==++count && cup.Has(id),"completion "+id);
                Require(RecipeBook.Error(cup,id)!="","duplicate");
                E();
                Require(hand.Held==cup && !s.Occupant,"retrieve "+id);
            }
            Require(cup.RecipeName==recipe.Name && cup.Volume<=8,"recipe "+recipe.Name);
            if(cup.Volume==8) Require(RecipeBook.Error(cup,Water).Contains("overflow"),"capacity");
            Debug.Log($"Coffee passed {recipe.Name} {cup.Vessel} volume={cup.Volume} fill={cup.Fill}");
            Bin(hand); E(); E();
            Require(!hand.Held && cup.Location==CupLocation.Disposed && !cup.gameObject.activeSelf,"discard");
            recipes++;
        }
        Debug.Log("Coffee checks passed: "+recipes);
    }
}
#endif
