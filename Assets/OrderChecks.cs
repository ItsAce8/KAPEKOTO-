#if UNITY_EDITOR || PLAYER_CHECK
using UnityEngine;
using static CoffeeChecks;

public static class OrderChecks
{
    public static void DestinationAim(CustomerManager m,int index)
    {
        if(index<0) Aim(m.hand,3.97f,1.62f,m.tray.position);
        else
        {
            var table=m.seats[index].parent.position;
            Aim(m.hand,table.x,table.z+(table.z<-2?1.23f:-1.23f),m.destinations[index].position);
        }
    }

    public static void Verify()
    {
        var m=Object.FindAnyObjectByType<CustomerManager>();
        var hand=m.hand;
        var input=hand.GetComponent<PlayerInteraction>();
        void E()=>input.Interact(true,false);
        m.PausedForChecks=false;
        void Step()
        {
            m.Tick(.05f);
            m.door.Swing(.05f);
            m.RefreshPanel();
            Require(m.Queue.Count<=3,"queue overflow");
            for(int i=0;i<m.Guests.Count;i++)
            for(int j=0;j<i;j++)
                Require(Vector3.Distance(m.Guests[i].transform.position,m.Guests[j].transform.position)>=.399f,"overlap");
        }
        void Wait(System.Func<bool> ready,string reason)
        {
            for(int i=0;i<500 && !ready();i++) Step();
            if(!ready())
            {
                foreach(var g in m.Guests) Debug.Log("Orders blocked "+g.name+" "+g.State+" "+g.transform.position);
                Require(false,reason);
            }
        }
        void Discard(){ Bin(hand); E(); }
        void Prepare(RecipeBook.Recipe recipe,bool paper)
        {
            Rack(hand,recipe.Small,paper); E();
            int count=0;
            foreach(var id in recipe.Steps)
            {
                var s=hand.stations[(int)id];
                Aim(hand,s.transform.position.x,2.5f,s.interaction.position);
                E(); E();
                Require(s.Occupant && s.Occupant.Busy,"start "+id);
                if(m.Active.Recipe==recipe && paper==m.Active.Paper)
                    Require(m.Active.CompletedSteps(s.Occupant)==count,"early checkmark");
                Require(!m.Serve(s.Occupant,m.Active.Destination,out _),"busy serve");
                hand.Advance(4); E();
                Require(hand.Held && hand.Held.Has(id),"prepare "+id);
                count++;
            }
        }

        int sales=0,tips=0,seen=0;
        for(int i=0;i<12;i++)
        {
            m.TestChoice=i;
            Rack(hand,false,false);
            Wait(()=>m.Active!=null,"activation "+i);
            var order=m.Active;
            Require(order.Number==i+1 && order.Guest.name=="Customer "+(i+1),"FIFO");
            Require(order.Paper==(i>=6) && order.Recipe==RecipeBook.Recipes[i%6],"choice "+i+" "+order.Recipe.Name+" "+order.Destination);
            Wait(()=>order.Guest.State==CustomerState.Seated || order.Guest.State==CustomerState.Pickup,"service "+i);
            if(i==0)
            {
                Wait(()=>m.Queue.Count==3 && m.Queue[2].State==CustomerState.Waiting,"full line");
                for(int q=0;q<3;q++) Require(m.Queue[q].transform.position==m.line[q].position,"slot");
                void Talk(Vector3 point,string expected)
                {
                    Aim(hand,-.72f,-1.46f,point);
                    Require(Physics.Raycast(hand.eyes.position,hand.eyes.forward,out var hit,2.7f),"person ray");
                    string reply=hand.Handle(hit,hit.collider.GetComponentInParent<InteractionTarget>(),true,false);
                    Require(reply.Contains(expected),"conversation "+hit.collider.name+" "+reply);
                }
                Talk(m.line[1].position+Vector3.up*1.2f,"Welcome");
                Aim(hand,.32f,-.54f,m.cashierPoint.position+Vector3.up*1.47f);
                Require(Physics.Raycast(hand.eyes.position,hand.eyes.forward,out var till,2.7f),"cashier ray");
                Require(hand.Handle(till,till.collider.GetComponentInParent<InteractionTarget>(),true,false)
                    .Contains(order.Recipe.Name),"cashier review "+till.collider.name);
            }
            int place=order.Destination;
            if(place>=0) seen|=1<<place;
            void Reject(int where)
            {
                var held=hand.Held;
                Require(held && !m.Serve(held,where,out _) && m.Active==order && m.Sales==sales &&
                    held.Location==CupLocation.Held,"invalid acceptance");
            }
            Rack(hand,order.Recipe.Small,order.Paper); E(); Reject(place); Discard();
            Prepare(order.Recipe,!order.Paper); Reject(place); Discard();
            Prepare(RecipeBook.Recipes[i%6==0?1:0],order.Paper); Reject(place); Discard();
            if(i%6>=3) { Prepare(RecipeBook.Recipes[2],order.Paper); Reject(place); Discard(); }
            Prepare(order.Recipe,order.Paper);
            Reject(place<0?0:-1);
            if(place>=0) Reject((place+1)%3);
            if(i==6) while(order.Elapsed<21) Step();
            if(i<6) while(order.Elapsed<9) Step();
            DestinationAim(m,place);
            var served=hand.Held;
            E();
            sales+=order.Price;
            if(order.Elapsed<=20) tips+=order.Price/10;
            Require(!hand.Held && served.Location==CupLocation.Served && m.Active==null &&
                order.Status==OrderStatus.Served && m.Sales==sales && m.Tips==tips,"delivery "+i);
            Require(!m.Serve(served,place,out _) && m.Sales==sales,"duplicate");
        }
        Rack(hand,false,false);
        Wait(()=>m.Active!=null,"last order");
        for(int i=0;i<1010;i++) Step();
        Require(m.Expired==1 && m.Completed==12 && m.Sales==sales && m.Tips==tips,"expiry");
        Require(seen==7 && m.Guests.Count<=5,"tables and departures "+seen);
        Debug.Log($"Orders verified 12/12, all tables, expired={m.Expired}, sales={sales}, tips={tips}, guests={m.Guests.Count}");
    }
}
#endif
