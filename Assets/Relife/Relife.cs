using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ByteDance.PICO.SpatialAdapter;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using EnhancedTouchSupport = UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace TheClick {
 public sealed class Relife : MonoBehaviour {
    public AudioSource music;
    public AudioClip introLoop, auctionLoop;
    public enum Step { Intro, Auction, Confirm, Handoff, Message }
    public Step Page {get; private set;}
    public int Lot {get; private set;}
    public int Choice {get; private set;}
    public int Returned {get; private set;}
    public int Sold {get; private set;}
    public int[] owners = {-1,-1,-1,-1,-1};
    readonly Dictionary<string,GameObject> pieces = new Dictionary<string,GameObject>();
    const string Key = "theclick.relife.1";
    float next, targetYaw;
    bool manual;
    Transform item;
    void OnEnable(){ EnhancedTouchSupport.Enable(); }
    void OnDisable(){ EnhancedTouchSupport.Disable(); }
    void Start(){ Initialize(true); }
    public void Initialize(bool resume){
        pieces.Clear();
        foreach(Transform t in transform) pieces.Add(t.name,t.gameObject);
        Page=Step.Intro; Lot=0; Choice=-1; Returned=Sold=0;
        for(int i=0;i<5;i++) owners[i]=-1;
        if(resume && PlayerPrefs.HasKey(Key)) {
            string saved=PlayerPrefs.GetString(Key);
            if(saved.Length==6 && saved[5]>='0' && saved[5]<='4'){
                for(int i=0;i<5;i++){
                    owners[i]=saved[i]=='a'?0:saved[i]=='b'?1:-1;
                    if(owners[i]>=0)Sold++;
                    if(owners[i]==1)Returned++;
                }
                Lot=saved[5]-'0';
                Page=Sold==5?Step.Handoff:Step.Auction;
                if(Sold<5)while(owners[Lot]>=0)Lot=(Lot+1)%5;
            }
        }
        Draw();
    }
    void Save(){
        if(!Application.isPlaying)return;
        if(Page==Step.Intro||Page==Step.Message)PlayerPrefs.DeleteKey(Key);
        else{
            string record="";
            foreach(int i in owners)record+=i==0?"a":i==1?"b":"-";
            PlayerPrefs.SetString(Key,record+Lot);
        }
        PlayerPrefs.Save();
    }
    public bool Press(string id){
        if(!pieces.TryGetValue(id,out var piece) || !piece.activeSelf)return false;
        if(id=="exit"){ if(Application.isPlaying) Application.Quit(); return true; }
        if(id=="begin" && Page==Step.Intro)Page=Step.Auction;
        else if(id.StartsWith("tab") && (Page==Step.Auction || Page==Step.Confirm)){
            int i=id[3]-'0'; if(owners[i]!=-1)return false;
            Lot=i; Choice=-1;Page=Step.Auction;
        }
        else if(id.StartsWith("item")){
            if(item){manual=true;targetYaw+=70;}
            return true;
        }
        else if(Page==Step.Auction && id.StartsWith("bid"+Lot)){
            Choice=id[4]-'0'; Page=Step.Confirm;
        }
        else if(Page==Step.Confirm && id=="back"){Choice=-1;Page=Step.Auction;}
        else if(Page==Step.Confirm && id=="deal"+Lot+Choice && owners[Lot]<0){
            owners[Lot]=Choice; Sold++; Returned+=Choice; Choice=-1;
            if(Sold==5)Page=Step.Handoff;
            else{do{Lot=(Lot+1)%5;}while(owners[Lot]>=0); Page=Step.Auction;}
        }
        else if(Page==Step.Handoff && id=="handoff")Page=Step.Message;
        else if(Page==Step.Message && id=="again"){Initialize(false); Save();return true;}
        else return false;
        Draw(); Save();
        if(Application.isPlaying)Debug.Log($"RE-LIFE {id} -> {Page} {Lot} {Sold}");
        return true;
    }
    readonly HashSet<string> visible=new HashSet<string>();
    void Show(string id){visible.Add(id);}
    public void Draw(){
        visible.Clear();
        Show("stage");Show("header");
        bool active=Page==Step.Confirm||Page==Step.Auction;
        if(Page==Step.Intro){Show("start");Show("begin");Show("exit");}
        if(active){
            Show("story"+Lot);Show("rim");Show("plinth");Show("item"+Lot);Show("hint");
            var model=pieces["item"+Lot].transform;
            if(model!=item){
                item=model; targetYaw=Lot==4?-18:12; manual=false;
                item.localRotation=Quaternion.Euler(9,targetYaw,0);
            }
            if(Page==Step.Auction){Show("heading");Show("bid"+Lot+"0");Show("bid"+Lot+"1");}
            else{Show("stamp");Show("deal"+Lot+Choice);Show("back");}
        } else item=null;
        if(Page==Step.Handoff){Show("closed");Show("handoff");}
        if(Page==Step.Message){Show("end"+Returned);Show("again");Show("exit");}
        if(Page!=Step.Intro)
            for(int i=0;i<5;i++)Show(owners[i]<0?"tab"+i+(i==Lot?"1":"0"):"sold"+i+owners[i]);
        foreach(var entry in pieces) {
            bool on=visible.Contains(entry.Key);
            if(entry.Value.activeSelf!=on) entry.Value.SetActive(on);
        }
        if(Application.isPlaying && music){
            AudioClip clip=active?auctionLoop:introLoop;
            if(clip && (music.clip!=clip || !music.isPlaying)){music.clip=clip;music.Play();}
        }
    }
    void Hit(GameObject obj){
        if(!obj || Time.unscaledTime<next)return;
        var t=obj.transform;
        while(t && t.parent!=transform)t=t.parent;
        if(t && Press(t.name))next=Time.unscaledTime+.32f;
    }
    bool downA,downB;
    void Check(SpatialInputControl c,ref bool held){
        if(c==null)return;
        var s=c.ReadValue();
        bool on=s.phase==Phase.Began||s.phase==Phase.Moved||s.phase==Phase.Stationary;
        if(on && !held && s.targetObject){Hit(s.targetObject);held=true;}
        if(!on)held=false;
    }
    void Update(){
        if(item) {
            if(!manual)targetYaw+=Time.unscaledDeltaTime*12f;
            item.localRotation=Quaternion.Slerp(item.localRotation,Quaternion.Euler(9,targetYaw,0),1f-Mathf.Exp(-9f*Time.unscaledDeltaTime));
        }
        var device=InputSystem.GetDevice<SpatialInputDevice>();
        if(device!=null){ Check(device.primary,ref downA);Check(device.secondary,ref downB); }
        foreach(var touch in Touch.activeTouches){
            if(touch.phase!=Phase.Began)continue;
            var input=SpatialInputSupport.GetInputState(touch);
            if(input.targetObject)Hit(input.targetObject);
        }
        // The desktop preview uses a camera ray, the PICO player uses spatial input.
        if(Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame && Camera.main){
            var ray=Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(Physics.Raycast(ray,out var hit,10f))Hit(hit.collider.gameObject);
        }
        var k=Keyboard.current;
        if(k==null || Time.unscaledTime<next)return;
        if(k.escapeKey.wasPressedThisFrame){if(Page==Step.Confirm)Press("back");else Application.Quit();}
        if(k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame){
            Press(Page==Step.Intro?"begin":Page==Step.Handoff?"handoff":Page==Step.Message?"again":Page==Step.Confirm?"deal"+Lot+Choice:"item"+Lot);
        } else if(Page==Step.Auction){
            if(k.digit1Key.wasPressedThisFrame) Press("bid"+Lot+"0");
            else if(k.digit2Key.wasPressedThisFrame) Press("bid"+Lot+"1");
        }
    }
 }
}
