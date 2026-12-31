using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    public partial class GalaxyHUD
    {
        RectTransform _command;
        readonly Button[] _commandTabs=new Button[4],_actions=new Button[8],_owners=new Button[2];
        readonly Text[] _fields=new Text[8],_captions=new Text[8];
        readonly Action[] _orders=new Action[8];
        Text _feedback,_economy;
        Image _commandIcon;
        int _tab,_routePage;
        string _originKey,_partnerKey,_groupKey,_confirm;
        float _confirmUntil,_nextCommand,_messageUntil;
        readonly List<SpaceProgram> _sources=new List<SpaceProgram>(),_targets=new List<SpaceProgram>();
        internal bool CommandOpen {get{return _command!=null && _command.gameObject.activeSelf;}}
        static readonly Color FleetTeal=new Color32(55,98,101,255);
        static readonly Color FleetDark=new Color32(33,34,38,252);
        static readonly Color FleetInk=new Color32(49,50,54,250);
        static readonly Color FleetGold=new Color32(222,184,115,255);
        static readonly Color FleetRed=new Color32(143,76,64,255);
        static readonly Color FleetMint=new Color32(154,214,192,255);
        RectTransform Box(RectTransform parent,string id,float x,float y,float w,float h,Color color)
        {
            var r=Panel(parent,id,color,Vector2.up,Vector2.up,Vector2.zero,Vector2.zero);
            r.pivot=Vector2.up;r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
            return r;
        }
        Text Line(RectTransform parent,string id,float x,float y,float w,float h,int size,Color color)
        {
            var t=TextAt(parent,id,"",size,TextAnchor.MiddleLeft,new Vector2(x,-y),new Vector2(w,h));
            FitLine(t);t.color=color;return t;
        }
        void BuildCommand(RectTransform root)
        {
            ButtonAt(root,"Command",L("星际指挥","Command"),new Vector2(894,-14),new Vector2(144,34),FleetTeal,ToggleCommand);
            _command=Box(root,"Frontier",360,96,746,641,FleetDark);
            Box(_command,"Edge",0,0,4,641,FleetGold);
            _commandIcon=Box(_command,"Insignia",22,10,34,35,Color.white).GetComponent<Image>();
            _commandIcon.preserveAspect=true;_commandIcon.raycastTarget=false;
            Line(_command,"Name",66,10,400,35,21,GalaxyColors.Title).text=L("星际指挥","Interstellar Command");
            ButtonAt(_command,"Close",L("关闭","Close"),new Vector2(638,-12),new Vector2(88,30),GalaxyColors.Close,ToggleCommand);
            string[] names={L("补给航线","Logistics"),L("殖民与外交","Diplomacy"),L("舰队部署","Fleet"),L("行星攻防","Invasion")};
            for(int i=0;i<4;i++){
                int index=i;
                _commandTabs[i]=ButtonAt(_command,"Tab"+i,names[i],new Vector2(22+177*i,-55),
                    new Vector2(172,36),GalaxyColors.Row,()=>{_tab=index;ResetCommand();});
            }
            for(int i=0;i<2;i++){
                int k=i;
                int x=22+i*354;
                Line(_command,"Side"+i,x,100,343,22,14,GalaxyColors.Hint).text=i==0?
                    L("指挥国家   ·   点击定位","Commanding nation   ·   Click to focus"):
                    L("目标国家   ·   点击定位","Target nation   ·   Click to focus");
                ButtonAt(_command,"Prev"+i,"<",new Vector2(x,-126),new Vector2(36,36),GalaxyColors.Row,()=>CycleOwner(k,-1));
                _owners[i]=ButtonAt(_command,"Focus"+i,"",new Vector2(x+40,-126),new Vector2(267,36),
                    GalaxyColors.Primary,()=>FocusOwner(k));
                FitLine(_owners[i].GetComponentInChildren<Text>());
                ButtonAt(_command,"Next"+i,">",new Vector2(x+311,-126),new Vector2(36,36),GalaxyColors.Row,()=>CycleOwner(k,1));
            }
            _economy=Line(_command,"Economy",23,170,704,37,15,FleetMint);
            for(int i=0;i<8;i++){
                float y=211+i*33;
                var row=Box(_command,"Data"+i,22,y,702,31,i%2==0?FleetInk:new Color32(41,42,46,255));
                _captions[i]=Line(row,"Label",12,0,136,31,15,GalaxyColors.Hint);
                _fields[i]=Line(row,"Value",150,0,539,31,16,GalaxyColors.Text);
                int index=i;
                var b=_actions[i]=ButtonAt(_command,"Action"+i,"",new Vector2(22+i%4*177,-487-i/4*44),
                    new Vector2(171,38),GalaxyColors.Button,()=>{var order=_orders[index];if(order!=null)order();});
                FitLine(b.GetComponentInChildren<Text>());
            }
            _feedback=Line(_command,"Status",24,581,696,43,15,GalaxyColors.Hint);
            _command.gameObject.SetActive(false);
            _originKey=_partnerKey=_groupKey=null;
            _tab=0;
        }

        internal void OpenCommand(string owner)
        {
            if(_command==null)return;
            _originKey=owner;_partnerKey=_groupKey=null;
            if(!CommandOpen)ToggleCommand();else ResetCommand();
        }
        void ToggleCommand()
        {
            bool open=!CommandOpen;
            if(open && _spacePanelOpen)ToggleSpacePanel();
            if(open)GalaxyWorldHUD.Instance?.Minimize();
            _command.gameObject.SetActive(open);
            if(!open)return;
            _command.SetAsLastSibling();
            ResetCommand();
        }
        void ResetCommand()
        {
            _messageUntil=0;_confirm=null;_routePage=0;
            _nextCommand=0;
            RefreshCommand();
        }
        void FocusOwner(int side)
        {
            var p=SpaceRuntime.FindProgram(side==0?_originKey:_partnerKey);
            if(p!=null)_view.Select(GalaxyRuntime.GetPlanet(p.planetId));
        }
        void CycleOwner(int side,int step)
        {
            var list=side==0?_sources:_targets;
            if(list.Count==0)return;
            string key=side==0?_originKey:_partnerKey;
            int index=list.FindIndex(p=>p.key==key);
            var next=list[(index+step+list.Count)%list.Count];
            if(side==0){_originKey=next.key;_groupKey=_partnerKey=null;}
            else _partnerKey=next.key;
            ResetCommand();
        }
        void Row(int i,string title,string text,Color? color=null)
        {
            _captions[i].text=title;
            _fields[i].text=text??"—";
            _fields[i].color=color??GalaxyColors.Text;
        }
        void ActionAt(int i,string name,Action act,Color? color=null)
        {
            _orders[i]=act;var b=_actions[i];
            b.interactable=act!=null;
            b.image.color=color??GalaxyColors.Button;
            b.GetComponentInChildren<Text>().text=name;
            if(!b.gameObject.activeSelf)b.gameObject.SetActive(true);
        }
        void Choice(int i,string name,string action,string value=null,Color? color=null)
        {ActionAt(i,name,()=>Submit(action,value),color);}
        void Message(string text,bool good=false)
        {
            _messageUntil=Time.unscaledTime+5;
            _feedback.text=text;_feedback.color=good?FleetMint:new Color32(246,165,125,255);
        }
        void Hint(string text)
        {
            if(Time.unscaledTime<_messageUntil)return;
            _feedback.text=text;_feedback.color=GalaxyColors.Hint;
        }
        void Submit(string cmd,string arg=null)
        {
            string code=cmd+arg+_originKey+_partnerKey;
            if((arg==StarContact.War || cmd=="independent" || cmd=="landing") &&
                (_confirm!=code || Time.unscaledTime>_confirmUntil)){
                _confirm=code;_confirmUntil=Time.unscaledTime+5;
                Message(L("再次点击同一命令确认，5 秒后取消。","Press the same command again within 5 seconds to confirm."));
                return;
            }
            _confirm=null;
            var s=SpaceRuntime.Data;
            if(s==null)return;
            var p=FrontierRelations.Find(s,_originKey);
            string error=SpaceRuntime.Issue(cmd,p,FrontierRelations.Find(s,_partnerKey),FleetRules.Group(s,_groupKey),arg);
            if(error==null && cmd=="commission" && s.craft.Count>0)_groupKey=s.craft[s.craft.Count-1].groupId;
            Message(error==null?L("命令已执行。","Order accepted."):FrontierText.Reason(error),error==null);
            _nextCommand=0;RefreshCommand();
        }
        string Nation(SpaceProgram p)
        {
            return p==null?L("暂无国家","No nation"):PlanetName(p.planetId)+"  /  "+ShortName(p.name??"?",18);
        }
        string Relation(SpaceSave s,SpaceProgram p,SpaceProgram q)
        {
            if(q==null)return "—";
            if(FrontierRelations.Enemies(s,p,q))return FrontierText.Status(StarContact.War);
            if(FrontierRelations.Family(p,q))return L("同一殖民体系","Colonial ties");
            return FrontierText.Status(FrontierRelations.Get(s,p.key,q.key)?.status);
        }
        string OnOff(bool value){return value?L("开","On"):L("关","Off");}
        string Countdown(double end)
        {
            double seconds=Math.Max(0,end-_save.galaxyClock);
            return seconds<60?Math.Ceiling(seconds)+L(" 秒"," s"):GameTime(seconds);
        }
        void RefreshCommand()
        {
            if(!CommandOpen || Time.unscaledTime<_nextCommand)return;
            _nextCommand=Time.unscaledTime+.35f;
            var s=SpaceRuntime.Data;
            _commandIcon.sprite=SpaceIcons.GetKind(_tab==0?SpacecraftKind.Freighter:_tab==1?SpacecraftKind.Station:
                _tab==2?SpacecraftKind.Battleship:SpacecraftKind.Lander);
            for(int i=0;i<4;i++)_commandTabs[i].image.color=i==_tab?FleetTeal:GalaxyColors.Row;
            for(int i=0;i<8;i++){_orders[i]=null;Row(i,"","");}
            _sources.Clear();_targets.Clear();
            if(s!=null)foreach(var a in s.programs)if(a!=null && a.active)_sources.Add(a);
            if(_sources.Count==0){
                _economy.text=L("还没有建立文明。先在地面建立城市，发展工业和航天。","Found a city and develop industry and spaceflight.");
                foreach(var b in _owners)b.GetComponentInChildren<Text>().text="—";
                foreach(var b in _actions)b.gameObject.SetActive(false);
                Hint(L("支持任何已访问星球上的国家。","Nations from all visited worlds can appear here."));
                return;
            }
            var p=_sources.Find(x=>x.key==_originKey);
            if(p==null){
                string home=_view.Selected?.id??GalaxyRuntime.LoadedPlanetId;
                p=_sources.Find(x=>x.planetId==home && x.baseStatus==SpaceBaseStatus.Operational)??
                    _sources.Find(x=>x.planetId==home)??_sources[0];
                _originKey=p.key;_groupKey=null;
            }
            foreach(var a in _sources)if(a.planetId!=p.planetId)_targets.Add(a);
            var q=_targets.Find(x=>x.key==_partnerKey)??_targets.Find(x=>x.motherProgram==p.key)??
                _targets.Find(x=>x.key==p.motherProgram)??(_targets.Count>0?_targets[0]:null);
            _partnerKey=q?.key;
            _owners[0].GetComponentInChildren<Text>().text=Nation(p);
            _owners[1].GetComponentInChildren<Text>().text=Nation(q);
            _economy.text=FrontierText.Manifest(new Freight(p.frontier.food,p.frontier.wood,p.industry.steel,p.industry.parts))+
                L("    /    火箭 ","    /    Rockets ")+p.depot.rockets+L("   推进剂 ","   Fuel ")+p.depot.propellant+L("   气体 ","   Gas ")+p.gasStockpile;
            var groups=s.groups.FindAll(g=>g.owner==p.key);
            var group=groups.Find(g=>g.id==_groupKey);
            if(group==null && _groupKey!="+" && groups.Count>0)group=groups[0];
            _groupKey=group?.id??"+";
            if(_tab==0)Routes(s,p,q);
            if(_tab==1)Diplomacy(s,p,q);
            if(_tab==2)Navy(s,p,q,groups,group);
            if(_tab==3)Assault(s,p,q,groups,group);
            for(int i=0;i<8;i++)if(_orders[i]==null)_actions[i].gameObject.SetActive(false);
        }
        void Track(Spacecraft craft)
        {
            if(craft==null || !SpaceRuntime.Data.craft.Contains(craft)){Message(L("该飞船已离场。","The ship has left."));return;}
            _view.SelectCraft(craft);ToggleCommand();
        }

        string RouteState(Shipment r)
        {
            string eta=r.state==Shipment.Transit?"  ·  "+Countdown(r.arrival):"";
            return r.id.ToUpperInvariant()+"    "+PlanetName(r.source)+" → "+PlanetName(r.destination)+
                "    "+FrontierText.Status(r.state)+"    "+r.delivered.Units+"/"+r.loaded.Units+eta;
        }
        void Routes(SpaceSave s,SpaceProgram p,SpaceProgram q)
        {
            var a=GalaxyRuntime.GetPlanet(p.planetId);
            var b=q==null?null:GalaxyRuntime.GetPlanet(q.planetId);
            string reason=StarFreight.RouteError(s,p,q,a,b,SpaceRuntime.Tuning().ObjectLimit);
            bool cross=b!=null && StarAtlas.Crossing(a.id,b.id);
            string tag=b==null?L("尚无异星国家","No off-world nation"):PlanetName(p.planetId)+
                " → "+PlanetName(q.planetId)+"    ·    "+Relation(s,p,q);
            if(reason==null && StarFreight.Quote(s,p,q,_cargo,false).Units==0)reason="empty";
            Row(0,L("航线","Route"),tag,FleetGold);
            Row(1,L("目的地库存","Destination"),q==null?"—":FrontierText.Manifest(new Freight(q.frontier.food,
                q.frontier.wood,q.industry.steel,q.industry.parts))+(FrontierRelations.Hungry(q)?L("    缺粮","    Hungry"):""),
                q!=null && FrontierRelations.Hungry(q)?new Color32(255,172,116,255):GalaxyColors.Text);
            Row(2,L("预计装货","Load preview"),FrontierText.Manifest(StarFreight.Quote(s,p,q,_cargo,false)));
            Row(3,L("预计消耗","Launch cost"),b==null?"—":L("火箭 1    推进剂 ","1 rocket    Fuel ")+StarFreight.Fuel(a,b)+
                (cross?L("    气体 3","    Gas 3"):"")+"    ·    "+L("飞行 ","Flight ")+
                GameTime(Math.Max(5,SpaceRules.TransferYears(a,b,p.propulsionLevel,false)*60)));
            Row(4,L("航线状态","Readiness"),reason==null?L("航路开放","Route open"):FrontierText.Reason(reason),
                reason==null?FleetMint:GalaxyColors.Hint);
            var logs=s.freight.FindAll(r=>r.from==p.key || r.to==p.key);
            int pages=Math.Max(1,(logs.Count+2)/3);
            _routePage=Math.Min(pages-1,_routePage);
            for(int i=0;i<3;i++){
                int n=logs.Count-1-_routePage*3-i;
                Row(5+i,i==0?L("货单 ","Logs ")+(_routePage+1)+"/"+pages:"",n<0?(i==0?L("尚无运输记录","No deliveries"):""):RouteState(logs[n]));
            }
            string cargo=_cargo==StarFreight.Industry?L("工业回运","Industry"):_cargo==StarFreight.Relief?L("紧急口粮","Relief"):L("常规补给","Supplies");
            ActionAt(0,cargo+"  >",()=>{_cargo=_cargo==StarFreight.Supply?StarFreight.Relief:_cargo==StarFreight.Relief?StarFreight.Industry:StarFreight.Supply;ResetCommand();});
            Choice(1,L("派遣货船","Dispatch"),"freight",_cargo,FleetTeal);
            Choice(2,L("自动调度  ","Auto  ")+OnOff(p.frontier.automatic),"automatic");
            ActionAt(3,L("交换两国","Swap sides"),()=>{if(q==null)return;_originKey=q.key;_partnerKey=p.key;_groupKey=null;ResetCommand();});
            ActionAt(4,L("上一页","Previous"),()=>{_routePage=(_routePage+pages-1)%pages;_nextCommand=0;});
            ActionAt(5,L("下一页","Next"),()=>{_routePage=(_routePage+1)%pages;_nextCommand=0;});
            var active=s.craft.Find(x=>x.kind==SpacecraftKind.Freighter && x.ownerKey==p.key && x.recipient==q?.key);
            if(active!=null)ActionAt(6,L("跟随货船","Track freighter"),()=>Track(active),FleetTeal);
            if(q!=null)ActionAt(7,L("查看航线","View route"),()=>{
                _view.Plot(p.planetId,q.planetId,active);ToggleCommand();
            });
            Hint(q==null?L("先在另一星球建立城市，或派出殖民船。","Found a city on another world or launch a colony ship."):
                L("点击货种切换口粮、建材和工业品。每次发射保留本国城市的安全库存。","Cycle cargo to change the load. Cities keep their safety reserves."));
        }
        string _cargo=StarFreight.Supply;

        void Diplomacy(SpaceSave s,SpaceProgram p,SpaceProgram q)
        {
            var f=p.frontier;bool colony=FrontierRelations.Dependent(p);
            var parent=FrontierRelations.Find(s,p.motherProgram);
            var treaty=q==null?null:FrontierRelations.Get(s,p.key,q.key);
            Row(0,L("政体","Government"),colony?FrontierText.Status(f.mode):
                f.independent?FrontierText.Status("free"):L("主权国家","Sovereign nation"),FleetGold);
            Row(1,L("母国","Origin"),parent==null?"—":Nation(parent));
            Row(2,L("自治 / 忠诚","Autonomy / Loyalty"),p.motherProgram==null?"—":Math.Round(f.autonomy)+" %   /   "+Math.Round(f.loyalty)+" %"+
                (colony?"    ·    "+FrontierText.Status(f.policy):""));
            Row(3,L("民生","Settlement"),p.population+L(" 人   ·   空余住房 "," residents   ·   Free homes ")+
                Math.Max(0,f.housing-p.population)+L("   ·   待安置 ","   ·   Pending ")+f.birthsPending+
                (FrontierRelations.Hungry(p)?L("   ·   缺粮","   ·   Hunger"):""));
            Row(4,L("领地","Dependencies"),s.programs.FindAll(x=>x.active && x.motherProgram==p.key && FrontierRelations.Dependent(x)).Count+
                L(" 个殖民地   ·   累计收货 "," colonies   ·   Received ")+f.received+L("   发货 ","   Sent ")+f.sent);
            Row(5,L("双边关系","Relations"),Relation(s,p,q)+(treaty==null?"":"    ·    "+treaty.deliveries+L(" 次交付"," deliveries")),FleetMint);
            Row(6,L("目的地","Other nation"),q==null?"—":Nation(q)+"    ·    "+q.population+L(" 人"," residents"));
            var last=s.events.FindLast(e=>e.ownerKey==p.key && (e.type=="Revolt" || e.type=="Independent" || e.type=="Autonomy" ||
                e.type=="FirstContact" || e.type=="TradePact" || e.type=="StarWar" || e.type=="Truce" || e.type=="Succession"));
            Row(7,L("外交记录","Last event"),last==null?"—":EventText(last));
            if(treaty==null)Choice(0,L("建立联系","Contact"),"contact");
            Choice(1,L("签订通商","Trade pact"),"treaty",StarContact.Trade,FleetTeal);
            Choice(2,L("议和停战","Truce"),"treaty",StarContact.Peace);
            Choice(3,L("宣战","Declare war"),"treaty",StarContact.War,FleetRed);
            if(colony){
                Choice(4,FrontierText.Status(f.policy)+"  >","policy");
                Choice(5,L("授予独立","Independence"),"independent",null,FleetRed);
            }
            ActionAt(6,L("切换至殖民地","Select colony"),()=>{
                var child=_sources.Find(x=>x.motherProgram==p.key && FrontierRelations.Dependent(x));
                if(child==null){Message(L("该国没有直属殖民地。","No dependent colonies."));return;}
                _partnerKey=p.key;_originKey=child.key;_groupKey=null;ResetCommand();
            });
            Hint(colony?L("自治宪章提高忠诚和自治度，征缴强化回运。长期缺粮可能导致独立战争。",
                "Charters build loyalty. Tribute favours exports. Prolonged hunger can trigger revolt."):
                L("探测器抵达后建立联系。开启自动调度的友好国家可自行签订通商协议。",
                "Probes establish contact. Peaceful nations with automation can agree to trade."));
        }
        void GroupSelect(List<NavalGroup> groups,NavalGroup g,int slot)
        {
            ActionAt(slot,g==null?L("新编队  >","New group  >"):L("编队  ","Group  ")+g.id.ToUpperInvariant()+"  >",()=>{
                int i=groups.IndexOf(g)+1;
                _groupKey=i<groups.Count?groups[i].id:"+";ResetCommand();
            });
        }
        string GroupName(SpaceSave s,NavalGroup g)
        {
            if(g==null)return L("新建编队   ·   选择舰种并建造首舰","New group   ·   Commission the first ship");
            return g.name+"    "+FleetRules.Count(s,g)+"/6    ·    "+FrontierText.Status(g.order)+
                "    "+PlanetName(g.planet)+(g.target==null?"":" → "+PlanetName(g.target)+"   "+Countdown(g.arrival));
        }
        void Navy(SpaceSave s,SpaceProgram p,SpaceProgram q,List<NavalGroup> groups,NavalGroup g)
        {
            Row(0,L("当前编队","Fleet"),GroupName(s,g),FleetGold);
            Row(1,L("船坞","Shipyard"),BaseName(p.baseStatus)+"    ·    "+PropulsionNameHud(p.propulsionLevel)+"    ·    "+
                (p.stationBuilt?L("已有空间站","Station online"):L("无空间站","No station")));
            int n=0;
            if(g!=null)foreach(var c in s.craft){
                if(c.groupId!=g.id || n>=6)continue;
                int hp=OrbitalCombat.Hull(c);
                Row(2+n++,KindName(c.kind),c.id.ToUpperInvariant()+"    ·    "+PhaseName(c.phase)+
                    L("    ·    耐久 ","    ·    Hull ")+(hp-c.hullDamage)+"/"+hp+L("    火力 ","    Attack ")+FleetRules.Attack(c.kind));
            }
            if(n==0){
                Row(2,L("护卫舰","Frigate"),L("钢 8  ·  零件 4  ·  推进剂 4    /    快速护航","8 steel, 4 parts, 4 fuel    /    Fast escort"));
                Row(3,L("巡洋舰","Cruiser"),L("钢 16  ·  零件 9  ·  推进剂 6    /    需要空间站","16 steel, 9 parts, 6 fuel    /    Station required"));
                Row(4,L("战列舰","Battleship"),L("钢 30  ·  零件 16  ·  推进剂 9    /    聚变主力舰","30 steel, 16 parts, 9 fuel    /    Fusion required"));
                Row(5,L("编队上限","Capacity"),groups.Count+" / 3    ·    "+L("每队最多 6 艘舰船","Up to 6 ships per fleet"));
            }
            GroupSelect(groups,g,0);
            Choice(1,L("建造护卫舰","Frigate"),"commission",SpacecraftKind.Frigate,FleetTeal);
            Choice(2,L("建造巡洋舰","Cruiser"),"commission",SpacecraftKind.Cruiser,FleetTeal);
            Choice(3,L("建造战列舰","Battleship"),"commission",SpacecraftKind.Battleship,FleetTeal);
            Choice(4,L("巡防自动化  ","Navy AI  ")+OnOff(p.frontier.patrol),"patrol");
            Choice(5,L("派往目标护航","Escort"),"fleet",NavalGroup.Escort);
            Choice(6,L("召回母星","Recall"),"fleet",NavalGroup.Recall);
            var leader=g==null?null:s.craft.Find(x=>x.groupId==g.id);
            if(leader!=null)ActionAt(7,L("跟随舰队","Track fleet"),()=>Track(leader));
            Hint(L("每艘消耗 1 枚火箭。护卫 / 巡洋 / 战列消耗钢材 8 / 16 / 30，零件 4 / 9 / 16。",
                "One rocket per ship. Frigate / cruiser / battleship cost 8/16/30 steel and 4/9/16 parts."));
        }
        void Assault(SpaceSave s,SpaceProgram p,SpaceProgram q,List<NavalGroup> groups,NavalGroup g)
        {
            var dest=q==null?null:GalaxyRuntime.GetPlanet(q.planetId);
            Row(0,L("当前编队","Fleet"),GroupName(s,g),FleetGold);
            Row(1,L("目标","Target"),Nation(q)+"    ·    "+Relation(s,p,q)+(q==null?"":"    ·    "+
                (FleetRules.Blockaded(s,q)?L("已封锁","Blockaded"):L("轨道畅通","Open orbit"))));
            int step=p.frontier.defence+1;
            Row(2,L("本国防空","Home defence"),(step-1)+"/3    ·    "+(step<4?L("升级需钢材 ","Upgrade costs ")+
                step*6+L("  零件 "," steel, ")+step*3+L(""," parts"):L("满级","Max"))+
                (FleetRules.Blockaded(s,p)?L("    ·    正被封锁","    ·    Blockaded"):""));
            Row(3,L("对方防空","Target defence"),q==null?"—":q.frontier.defence+L("/3   ·   驻军优先拦截登陆舰","/3   ·   Landing ships targeted first"));
            Row(4,L("登陆消耗","Landing cost"),dest==null?"—":L("火箭 1   钢材 10   零件 6   推进剂 ","1 rocket   10 steel   6 parts   Fuel ")+
                (4+StarFreight.Fuel(GalaxyRuntime.GetPlanet(p.planetId),dest))+L("   部队 3–8 人","   Crew 3–8"));
            string reason=Expedition.Validate(s,p,q,GalaxyRuntime.GetPlanet(p.planetId),dest,SpaceRuntime.Tuning().ObjectLimit);
            if(reason==null && p.planetId!=GalaxyRuntime.LoadedPlanetId)reason="load";
            Row(5,L("登陆条件","Readiness"),reason==null?L("具备出征条件","Ready to embark"):FrontierText.Reason(reason));
            var landing=s.landings.FindLast(x=>x.from==p.key && (q==null || x.to==q.key));
            Row(6,L("远征报告","Expedition"),landing==null?"—":PlanetName(landing.destination)+"    ·    "+FrontierText.Status(landing.stage)+
                (landing.deployed>0?L("    已登陆 ","    Deployed ")+landing.deployed:""),FleetMint);
            var last=s.events.FindLast(x=>(x.ownerKey==p.key || x.ownerKey==q?.key) &&
                (x.type=="OrbitalKill" || x.type=="DefenceKill" || x.type=="Beachhead" || x.type=="Withdrawal"));
            Row(7,L("交战记录","Combat log"),last==null?"—":EventText(last));
            GroupSelect(groups,g,0);
            Choice(1,L("下令封锁","Blockade"),"fleet",NavalGroup.Blockade,FleetRed);
            Choice(2,L("召回母星","Recall"),"fleet",NavalGroup.Recall);
            Choice(3,L("升级防空","Upgrade defence"),"battery",null,FleetTeal);
            Choice(4,L("派遣登陆舰","Send troops"),"landing",null,FleetRed);
            if(dest!=null)ActionAt(5,L("定位战区","View target"),()=>{_view.Select(dest);ToggleCommand();});
            var lander=landing==null?null:s.craft.Find(x=>x.id==landing.ship);
            if(lander!=null)ActionAt(6,L("跟随登陆舰","Track lander"),()=>Track(lander));
            Hint(L("封锁敌方轨道后派兵。登陆舰抵达后进入目标地图，部队将建立前哨或增援盟城。",
                "Blockade the target first. Enter its map after arrival to deploy or reinforce troops."));
        }
    }
}

