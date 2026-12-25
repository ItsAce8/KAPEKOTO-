#if UNITY_EDITOR || PLAYER_CHECK
using UnityEngine;
using static CoffeeChecks;
using static GameState;

// Live scene tests with a controlled clock for exact deadline and reset cases.
public static class ShiftChecks
{
    public static void Verify()
    {
        var game=Object.FindAnyObjectByType<GameManager>();
        var m=game.GetComponent<CustomerManager>();
        var hand=m.hand;
        var input=game.GetComponent<PlayerInteraction>();
        var espresso=hand.stations[(int)Ingredient.Espresso];
        game.TestPreference(true);
        game.Home();
        var spawn=game.transform.position;
        void Click(string caption)=>game.Hud.FindAction(caption).onClick.Invoke();
        void E(){ input.Interact(true,false); game.CheckDelivery(); }
        void GetCup(bool paper=false){ Rack(hand,false,paper); E(); Require(hand.Held,"cup"); }
        void Dock(CoffeeStation station)
        {
            Aim(hand,station.transform.position.x,2.5f,station.interaction.position);
            E(); E();
            Require(station.Occupant && station.Occupant.Busy,"dock");
        }
        void Clean()
        {
            Require(!hand.Held && !hand.Selected && !hand.RecipeCup && !espresso.Occupant &&
                !espresso.Pouring && !m.door.Opening && m.Active==null && m.Guests.Count==0 &&
                m.Queue.Count==0 && m.Tips+m.Sales+m.Completed+m.Expired==0 &&
                Object.FindObjectsByType<Cup>().Length==0 && Object.FindObjectsByType<Customer>().Length==1 &&
                game.transform.position==spawn,"reset");
        }
        Click("Play");
        Require(game.State==Practice && !game.Practiced,"first launch");
        for(int i=0;i<2;i++)
        {
            Clean();
            game.Advance(75);
            Require(m.Guests.Count==1 && m.Active?.Recipe.Name=="Americano" && !m.Active.Paper &&
                m.Active.Elapsed==0 && m.Active.Guest.State==CustomerState.Seated,"untimed");
            GetCup();
            Dock(espresso);
            game.Advance(1);
            var cup=espresso.Occupant;
            float progress=cup.Progress;
            game.ToggleBook();
            game.Advance(30);
            Require(game.State==Book && cup.Progress==progress,"book freezes");
            game.ToggleBook();
            Require(game.State==Paused,"book back");
            Click("Resume");
            game.Advance(2.1); E();
            OrderChecks.DestinationAim(m,0); E();
            Require(hand.Held==cup && game.Playing,"incomplete");
            Dock(hand.stations[(int)Ingredient.Water]);
            game.Advance(1.1); E();
            OrderChecks.DestinationAim(m,0); E();
            Require(game.State==TrialComplete && game.Practiced && m.Completed+m.Sales+m.Tips==0,"trial");
            Click(i==0?"Try Again":"Proceed to Game");
        }
        Clean();
        Require(game.State==Challenge && game.Clock=="05:00","challenge");
        foreach(int rate in new[]{10,30,60,120,240})
        {
            for(int i=0;i<rate*2;i++) game.Advance(1.0/rate);
            Require(System.Math.Abs(game.Remaining-298)<.00001,"rate "+rate);
            game.Pause(); Click("Restart"); Clean();
        }
        // Stand in the entrance lane, then clear it and let the same guest continue.
        Aim(hand,.22f,-3.3f,new Vector3(.22f,1,-4));
        game.Advance(9);
        Require(m.Active==null && m.Queue.Count>0,"blocked entrance");
        var first=m.Queue[0];
        Rack(hand,false,false);
        game.Advance(12);
        Require(m.Active?.Guest==first,"customer resumed");
        game.Pause(); Click("Restart"); Clean();
        GetCup(); game.Pause();
        var held=hand.Held;
        input.Interact(false,true);
        E();
        Require(hand.Held==held && game.State==Paused,"paused input");
        Click("Restart"); Clean();
#if UNITY_EDITOR
        Aim(hand,espresso.transform.position.x,2.5f,espresso.interaction.position);
        E();
        Require(!espresso.Pouring && !espresso.Occupant,"empty machine");
        GetCup(); Dock(espresso);
        var pouring=espresso.Occupant;
        pouring.Discard();
        Require(pouring.Busy && pouring.Location==CupLocation.Docked,"discard during pour");
        GetCup();
        Require(!espresso.Dock(hand.Held) && espresso.Occupant==pouring,"occupied machine");
        game.Pause(); Click("Restart"); Clean();
#endif
        GetCup(); Dock(espresso); game.Advance(.5); game.Pause(); Click("Restart"); Clean();
        GetCup(); Aim(hand,-1.55f,1.6f,new Vector3(-1.55f,0,2.6f)); input.Interact(false,true);
        Require(!hand.Held,"placed"); game.Pause(); Click("Restart"); Clean();

        m.TestChoice=0;
        game.Advance(9);
        Rack(hand,true,false); E(); Dock(espresso);
        game.Advance(3.1); E(); OrderChecks.DestinationAim(m,0); E();
        Require(m.Completed==1 && m.Guests[0].State==CustomerState.Drinking,"drinking");
        game.Pause(); Click("Restart"); Clean();
        m.TestChoice=6;
        game.Advance(9);
        game.Advance(49-m.Active.Elapsed);
        Rack(hand,true,true); E(); Dock(espresso); game.Advance(1.2);
        Require(m.Expired==1 && m.Sales==0 && espresso.Occupant.Busy,"expiry while preparing");
        game.Pause(); Click("Restart"); Clean();
        m.TestChoice=6;
        for(int i=0;i<5;i++)
        {
            Rack(hand,true,true);
            game.Advance(i<4?6:game.Remaining-3.2);
            E(); Dock(espresso); game.Advance(3.1); E();
            if(i==4)
            {
                game.Advance(game.Remaining-.001);
                game.Pause(); game.Advance(10);
                Require(game.State==Paused && game.Remaining>0 && game.Remaining<.002,"last ms");
                Click("Resume");
            }
            OrderChecks.DestinationAim(m,-1); E();
            Require(m.Completed==i+1,"last drink "+i+" "+m.Active?.Guest.State);
        }
        Require(game.State==Victory && m.Sales==45000 && game.Satisfaction==50,"victory "+string.Join(", ",game.Statistics()));
        double stopped=game.Remaining;
        game.Advance(1); E();
        Require(game.Remaining==stopped && m.Completed==5 && m.Sales==45000,"stopped");
        Click("Play Again"); Clean();
        m.TestChoice=6;
        Rack(hand,true,true); game.Advance(296); E(); Dock(espresso); game.Advance(3.1); E();
        OrderChecks.DestinationAim(m,-1);
        var late=hand.Held;
        game.Advance(game.Remaining);
        E();
        Require(game.State==Failure && game.Clock=="00:00" && game.Missed==6 &&
            m.Active!=null && m.Sales==0 && late && !m.Serve(late,-1,out _),"closing");
        Click("Play Again"); Clean();
        game.Pause(); Click("Main Menu"); Click("Return to Main Menu"); Click("Play");
        Require(game.State==Challenge && game.Practiced,"return");
        game.TestPreference(true);
        Debug.Log("Shift checks passed: practice twice, blocked entrance, pause, resets, 10/30/60/120/240, expiry, final millisecond, closing");
    }
}
#endif
