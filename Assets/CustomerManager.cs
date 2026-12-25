using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CustomerState;

public class CustomerManager : MonoBehaviour
{
    public Customer prefab;
    public Transform cashierPoint, outside, inside, tray;
    public Transform[] line, pickup, seats, destinations;
    public DoorController door;
    public CupHandler hand;
    public Text panel;
    [Min(.1f)] public float speed=1.65f, interval=3.4f, stay=11;
    public readonly List<Customer> Guests=new();
    public readonly List<Customer> Queue=new();
    readonly Customer[] tables=new Customer[3];
    Customer cashier, crossing, exitLane;
    public CustomerOrder Active { get; private set; }
    public int Sales { get; private set; }
    public int Tips { get; private set; }
    public int Completed { get; private set; }
    public int Expired { get; private set; }
    public int Spawned { get; private set; }
    float arrival, work;
    int number, lastSecond=-1, lastOrder=-1, lastSteps=-1;
    string lastStatus, result="Waiting for a customer";
#if UNITY_EDITOR || PLAYER_CHECK
    public bool PausedForChecks { get; set; }
#endif
    public bool Training { get; private set; }
    GameManager game;

    public void ResetSession(bool training)
    {
        Training=training;
        foreach(var guest in Guests)
        {
            guest.gameObject.SetActive(false);
            Destroy(guest.gameObject);
        }
        Guests.Clear();
        Queue.Clear();
        System.Array.Clear(tables,0,tables.Length);
        crossing=exitLane=null;
        Active=null;
        Sales=Tips=Completed=Expired=Spawned=number=0;
        work=arrival=0;
        lastOrder=-1;
        result=training?"Wait for your customer":"Waiting for a customer";
#if UNITY_EDITOR || PLAYER_CHECK
        PausedForChecks=false;
        TestChoice=-1;
#endif
        cashier.Animate(0,false,0);
        door.ResetDoor();
        RefreshPanel();
    }
#if UNITY_EDITOR || PLAYER_CHECK
    public int TestChoice=-1;
#endif
    static Vector3 P(float x,float z)=>new(x,0,z);
    public string Location(int index)=>index<0?"Pickup":$"Table {index+1:00}";

    void Awake()
    {
        game=GetComponent<GameManager>();
        cashier=Instantiate(prefab,cashierPoint);
        cashier.transform.localRotation=Quaternion.Euler(0,180,0);
        cashier.Dress(2,true);
        cashier.name="Cashier NPC";
#if UNITY_EDITOR || PLAYER_CHECK
        var args=System.Environment.GetCommandLineArgs();
        PausedForChecks=System.Array.IndexOf(args,"-playerCheck")>=0 ||
            System.Array.IndexOf(args,"-orderCheck")>=0 || System.Array.IndexOf(args,"-coffeeCheck")>=0;
#if UNITY_EDITOR
        PausedForChecks=Application.isBatchMode;
#endif
#endif
    }

    public bool BlocksDoor(Vector3 pivot,Quaternion rotation,Bounds bounds)
    {
        foreach(var guest in Guests)
        {
            Vector3 p=Quaternion.Inverse(rotation)*(guest.transform.position-pivot);
            p.y=bounds.center.y;
            if(bounds.SqrDistance(p)<.04f) return true;
        }
        return false;
    }

    Vector3 SpawnPoint=>P(.22f,outside.position.z-.55f);
    bool Occupied(Vector3 next,Customer mover)
    {
        Vector3 player=hand.transform.position;
        player.y=0;
        float distance=(player-next).sqrMagnitude;
        if(distance<.47f*.47f && (!mover || distance<=(player-mover.transform.position).sqrMagnitude)) return true;
        foreach(var other in Guests)
            if(other!=mover && (other.transform.position-next).sqrMagnitude<.4f*.4f) return true;
        return false;
    }

    void Spawn()
    {
        var guest=Instantiate(prefab,SpawnPoint,Quaternion.identity);
        guest.Dress(Spawned++);
        guest.name="Customer "+Spawned;
        guest.State=Entering;
        guest.Path.Enqueue(P(.22f,inside.position.z));
        guest.Path.Enqueue(P(.22f,-2.65f));
        Guests.Add(guest);
        Queue.Add(guest);
        arrival=interval;
    }

    void AdvanceLine()
    {
        for(int i=0;i<Queue.Count;i++)
        {
            var guest=Queue[i];
            if(guest.State==Entering) continue;
            var slot=line[i].position;
            if(guest.State==Waiting && Vector3.Distance(guest.transform.position,slot)<.01f) continue;
            guest.Path.Clear();
            if(guest.transform.position.x<.52f) guest.Path.Enqueue(P(.52f,slot.z));
            guest.Path.Enqueue(slot);
            guest.State=Advancing;
        }
    }

    void TakeOrder(Customer guest)
    {
        guest.State=Ordering;
        int table=System.Array.FindIndex(tables,t=>!t);
        int recipe=Random.Range(0,RecipeBook.Recipes.Length);
        bool glass=Random.value<.5f;
#if UNITY_EDITOR || PLAYER_CHECK
        if(TestChoice>=0) { recipe=TestChoice%6; glass=TestChoice<6; }
#endif
        if(Training) { recipe=game.practiceRecipe; glass=true; }
        if(!glass) table=-1;
        guest.Table=table;
        guest.Order=Active=new CustomerOrder(++number,guest,RecipeBook.Recipes[recipe],table);
        work=.9f;
        Queue.RemoveAt(0);
        AdvanceLine();
        var path=guest.Path;
        if(table<0)
        {
            guest.State=ToPickup;
            path.Enqueue(P(2.10f,-.88f));
            path.Enqueue(P(3.20f,pickup[0].position.z));
            path.Enqueue(pickup[0].position);
        }
        else
        {
            tables[table]=guest;
            guest.State=ToTable;
            var seat=seats[table].position;
            if(seat.x>0)
            {
                path.Enqueue(P(2.10f,-.88f));
                path.Enqueue(P(2.34f,-2.43f));
                path.Enqueue(P(seat.x,-2.43f));
            }
            else
            {
                path.Enqueue(P(.5f,-.88f));
                path.Enqueue(P(.5f,-1.68f));
                path.Enqueue(P(-1.6f,-1.8f));
                path.Enqueue(P(-1.6f,seat.z));
            }
            path.Enqueue(seat);
        }
    }

    void Leave(Customer guest)
    {
        guest.State=Leaving;
        var path=guest.Path;
        path.Clear();
        var p=guest.transform.position;
        float merge=-2.93f;
        // An order can expire en route if the player blocks the aisle.
        if(p.x>0 && p.z> -2.43f && (guest.Table>=0 || p.x<=2.6f))
        {
            float aisle=p.x>=1.17f?1.70f:.49f;
            path.Enqueue(P(aisle,p.z));
            path.Enqueue(P(aisle,merge));
        }
        else if(guest.Table<0)
        {
            path.Enqueue(P(3.25f,p.z));
            path.Enqueue(P(2.22f,-2.40f));
            path.Enqueue(P(1.85f,merge));
        }
        else if(p.x>0)
        {
            merge=-3.85f;
            path.Enqueue(P(p.x,merge));
        }
        else
        {
            merge=-4.12f;
            float aisle=Mathf.Max(-2.2f,p.x);
            path.Enqueue(P(aisle,p.z));
            path.Enqueue(P(aisle,merge));
        }
        path.Enqueue(P(-.22f,merge));
        path.Enqueue(P(-.22f,inside.position.z));
        path.Enqueue(P(-.22f,SpawnPoint.z));
    }

    void Arrive(Customer guest)
    {
        switch(guest.State)
        {
            case Entering:
                guest.State=Advancing;
                AdvanceLine();
                break;
            case Advancing:
                guest.State=Waiting;
                guest.transform.rotation=Quaternion.identity;
                break;
            case ToPickup:
                guest.State=Pickup;
                guest.transform.rotation=Quaternion.identity;
                break;
            case ToTable:
                guest.State=Seated;
                guest.transform.rotation=Quaternion.Euler(0,guest.transform.position.x<0?-90:90,0);
                if(crossing==guest) crossing=null;
                break;
            case Leaving:
                if(guest.Table>=0) tables[guest.Table]=null;
                if(exitLane==guest) exitLane=null;
                if(crossing==guest) crossing=null;
                Guests.Remove(guest);
                guest.Order=null;
                guest.gameObject.SetActive(false);
                Destroy(guest.gameObject);
                break;
        }
    }

    bool Walk(Customer guest,float dt)
    {
        if(guest.Path.Count==0) return false;
        var t=guest.transform;
        var goal=guest.Path.Peek();
        if(!door.Clear && ((guest.State==Entering && t.position.z<inside.position.z) ||
            (guest.State==Leaving && goal.z<inside.position.z))) return false;
        // Right table and pickup use the same narrow aisle.
        if((guest.State==ToTable && guest.Table==2) || (guest.State==Leaving && guest.Table<0 && goal.x>1.8f))
        {
            if(crossing && crossing!=guest) return false;
            crossing=guest;
        }
        if(guest.State==Leaving && goal.x<0 && goal.z>inside.position.z)
        {
            if(t.position.x>.62f)
                foreach(var incoming in Queue)
                    if(incoming.transform.position.x<.66f) return false;
            if(Vector3.Distance(t.position,goal)<.58f)
            {
                if(exitLane && exitLane!=guest) return false;
                exitLane=guest;
            }
        }
        var next=Vector3.MoveTowards(t.position,goal,speed*dt);
        if(Occupied(next,guest)) return false;
        Vector3 direction=goal-t.position;
        if(direction.sqrMagnitude>.000001f)
            t.rotation=Quaternion.Slerp(t.rotation,Quaternion.LookRotation(direction),dt*12);
        t.position=next;
        if(next==goal)
        {
            if(guest==crossing && guest.State==Leaving && goal.x<2) crossing=null;
            guest.Path.Dequeue();
            if(guest.Path.Count==0) Arrive(guest);
        }
        return true;
    }

    public void Tick(float dt)
    {
#if UNITY_EDITOR || PLAYER_CHECK
        if(PausedForChecks) return;
#endif
        if(!game.Legacy && !game.Playing) return;
        if(Active!=null && !Training)
        {
            Active.Elapsed+=dt;
            if(Active.Elapsed>=CustomerOrder.Patience)
            {
                Active.Status=OrderStatus.Expired;
                Expired++;
                result="Order expired";
                hand.Notify(result);
                Leave(Active.Guest);
                Active=null;
            }
        }
        arrival-=dt;
        if((!Training || Spawned==0) && arrival<=0 && Queue.Count<line.Length && !Guests.Exists(g=>g.State==Leaving) && !Occupied(SpawnPoint,null))
            Spawn();
        door.Requested=false;
        for(int i=0;i<Guests.Count;)
        {
            var guest=Guests[i];
            if(guest.State==Drinking && (guest.Stay-=dt)<=0) Leave(guest);
            bool walking=Walk(guest,dt);
            if(!guest.gameObject.activeSelf) continue;
            guest.Animate(dt,walking,stay-guest.Stay);
            if((guest.State==Entering || guest.State==Leaving) && guest.transform.position.z<=inside.position.z+.1f)
                door.Requested=true;
            i++;
        }
        if(Active==null && Queue.Count>0 && Queue[0].State==Waiting) TakeOrder(Queue[0]);
        work-=dt;
        cashier.Animate(dt,false,0,work>0);
    }

    public bool Destination(InteractionTarget target,Cup cup,out int location)
    {
        location=-1;
        if(target && target.door) return false;
        Vector3 p=hand.transform.position;
        float reach=1.58f;
        for(int i=0;i<destinations.Length;i++)
        {
            var center=seats[i].parent.position;
            float distance=Vector3.Distance(center,p);
            if(target && target.transform.IsChildOf(seats[i].parent) && distance<=1.65f)
            { location=i; return true; }
            if(cup && distance<=reach) { location=i; reach=distance; }
        }
        if(location>=0) return true;
        var offset=p-tray.position;
        return (target && target.label=="Pickup counter") ||
            (cup && Mathf.Abs(offset.x)<=1.12f && Mathf.Abs(offset.z)<=2.02f);
    }

    public bool Serve(Cup cup,int location,out string feedback)
    {
        if(!game.Legacy && !game.Playing) { feedback="Session inactive"; return false; }
        var order=Active;
        feedback=order==null?"No active order":order.Error(cup,location);
        if(feedback!="") return false;
        var guest=order.Guest;
        cup.MoveTo(CupLocation.Served,guest.Grip,Vector3.zero);
        order.Status=OrderStatus.Served;
        Active=null;
        if(Training) feedback=result="Trial Complete!";
        else
        {
            int tip=order.Elapsed<=CustomerOrder.TipWindow+1e-6?order.Price/10:0;
            Sales+=order.Price;
            Tips+=tip;
            Completed++;
            feedback=result="Served · "+GameManager.Money(order.Price)+(tip>0?" + "+GameManager.Money(tip)+" tip":"");
        }
        if(order.Paper) Leave(guest);
        else { guest.State=Drinking; guest.Stay=stay; }
        guest.Animate(0,false,0);
        return true;
    }

    public void RefreshPanel()
    {
        var order=Active;
        int second=order==null?0:(int)System.Math.Ceiling(CustomerOrder.Patience-order.Elapsed);
        var cup=hand.Selected;
        if(!cup && hand.RecipeCup && hand.RecipeCup.Location==CupLocation.Docked) cup=hand.RecipeCup;
        int steps=order?.CompletedSteps(cup)??0;
        string status=result;
        if(order!=null)
        {
            order.Status=order.Error(cup,order.Destination)==""?OrderStatus.Ready:OrderStatus.Preparing;
            status=order.Guest.State==ToTable || order.Guest.State==ToPickup?"Customer walking":
                order.Status==OrderStatus.Ready?"Ready · E to serve":second<=13?"Impatient":"Waiting for preparation";
        }
        if(lastOrder==number && lastSecond==second && lastSteps==steps && lastStatus==status) return;
        lastOrder=number; lastSecond=second; lastSteps=steps; lastStatus=status;
        panel.transform.parent.gameObject.SetActive(order!=null);
        if(order==null) return;
        string tint=second<=13?"#ffa68a":"#eabb81";
        string text=$"<b>Order #{number:000}</b>"+(Training?"":$"     <color={tint}>{second}s</color>")+"\n"+
            "<b>"+order.Recipe.Name+"</b>"+(Training?"":"    "+GameManager.Money(order.Price))+"\n"+
            (order.Paper?"Takeout":"Dine-in")+"   ·   "+(order.Recipe.Small?"Small":"Regular")+
            (order.Paper?" paper cup":" glass")+"\n"+status+"\n<color=#eabb81><b>PREPARATION</b></color>\n";
        for(int i=0;i<order.Recipe.Steps.Length;i++)
        {
            var dose=RecipeBook.Doses[order.Recipe.Steps[i]];
            text+=(i<steps?"<color=#a8bf9e><b>✓   ":$"{i+1}.   ")+dose.Name+"   ·   "+dose.Seconds+" s"+
                (i<steps?"</b></color>":"")+"\n";
        }
        text+="<color=#eabb81>E   Deliver to "+Location(order.Destination)+"</color>";
        panel.text=text;
        ((RectTransform)panel.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Ceil(panel.preferredHeight)+22);
    }
}
