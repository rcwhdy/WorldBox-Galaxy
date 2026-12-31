using System;

namespace Galaxy
{
    internal static class FrontierText
    {
        static string T(string zh,string en){return GalaxyCfg.English?en:zh;}
        internal static string Kind(string k)
        {
            switch(k){
                case SpacecraftKind.Frigate:return T("护卫舰","Frigate");
                case SpacecraftKind.Cruiser:return T("巡洋舰","Cruiser");
                case SpacecraftKind.Battleship:return T("战列舰","Battleship");
                case SpacecraftKind.Lander:return T("登陆舰","Landing ship");
                case SpacecraftKind.Freighter:return T("货运飞船","Freighter");
                default:return null;
            }
        }
        internal static string Manifest(Freight load)
        {
            return T("口粮 ","Food ")+load.food+T("   木材 ","   Wood ")+load.wood+
                T("   钢材 ","   Steel ")+load.steel+T("   零件 ","   Parts ")+load.parts;
        }
        internal static string Status(string id)
        {
            switch(id){
                case Shipment.Transit:return T("运输中","In transit");
                case Shipment.Approach:return T("进港中","Approaching");
                case Shipment.Waiting:return T("待入库","Awaiting storage");
                case Shipment.Complete:return T("已交付","Delivered");
                case Shipment.Lost:return T("已损失","Lost");
                case Shipment.Cancelled:return T("已撤销","Cancelled");
                case StarContact.Open:return T("已接触","Contact");
                case StarContact.Trade:return T("通商","Trading");
                case StarContact.Peace:return T("停战","Truce");
                case StarContact.War:return T("交战","War");
                case NavalGroup.Blockade:return T("封锁","Blockade");
                case NavalGroup.Escort:return T("护航","Escort");
                case NavalGroup.Patrol:return T("巡防","Patrol");
                case LandingOrder.Enroute:return T("远征中","En route");
                case LandingOrder.Holding:return T("突破防线","Approach");
                case LandingOrder.Ready:return T("等待登陆","Ready to land");
                case LandingOrder.Landed:return T("已登陆","Landed");
                case LandingOrder.Failed:return T("任务失败","Failed");
                case LandingOrder.Withdrawn:return T("撤回","Withdrawn");
                case "tribute":return T("征缴","Tribute");
                case "charter":return T("自治宪章","Charter");
                case "balanced":return T("均衡","Balanced");
                case "dependent":return T("直属殖民地","Dependency");
                case "autonomous":return T("自治领","Autonomous");
                case "free":return T("独立国家","Independent");
                default:return T("尚未接触","Unknown");
            }
        }
        internal static string Reason(string id)
        {
            switch(id){
                case "owner":return T("请先选择有城市的国家。","Select a living civilization with a city.");
                case "destination":return T("需要另一颗星球上的有效国家。","Choose an active civilization on a different world.");
                case "probe":return T("先向对方星球发射探测器，抵达后建立联系。","Send a probe to the other planet to make contact.");
                case "treaty":return T("需要殖民关系或通商协议。","A dependent colony or trade pact is required.");
                case "family":return T("同一殖民体系内已互通，独立后可以单独外交。","Members of the same colonial family already trade.");
                case "colony":return T("请把左侧国家切换到尚未独立的殖民地。","Select a dependent colony on the left.");
                case "duplicate":return T("同一目的地还有任务在执行或等待入库。","An existing mission is still active or awaiting storage.");
                case "orbital":return T("需要发展到航天阶段。","Advance to the space age.");
                case "base":return T("需要一座可运作的航天基地。","An operational spaceport is required.");
                case "station":return T("需要在母星建成空间站。","Build a station in home orbit.");
                case "fuel":return T("运载火箭或推进剂不足。","Insufficient rockets or propellant.");
                case "gas":return T("跨恒星航行需要 3 单位稀有气体。","Interstellar transit requires 3 gas.");
                case "empty":return T("没有可出口的余量，或目的地库存已满。","No exportable surplus or the destination is full.");
                case "drive":return T("推进技术不足，跨恒星航行需核聚变推进。","Insufficient range. Interstellar travel requires fusion.");
                case "limit":return T("已达到航天器数量上限。","The spacecraft limit has been reached.");
                case "fusion":return T("战列舰需要核聚变技术和聚变推进。","Battleships require fusion technology and a fusion drive.");
                case "blockade":return T("出发地正被封锁，请先解除封锁。","The source port is under blockade.");
                case "group":return T("选择母星舰队或新建编队。每国限 3 队，每队 6 艘。","Choose a home fleet or a new group. Limit 3 groups of 6.");
                case "moving":return T("舰队正在发射或转移，抵达后可改令。","Orders unlock after launch or transit.");
                case "war":return T("目标必须是正在交战的国家。","Select a hostile civilization.");
                case "warFirst":return T("请先停战，再签订通商协议。","Agree to a truce before trading.");
                case "siege":return T("需先派本国舰队抵达并封锁目标轨道。","Establish a blockade in the target orbit first.");
                case "troops":return T("需要至少 3 名可出征的成年居民，每城至少留守 3 人。","Need 3 eligible adults. At least 3 residents must stay in each city.");
                case "load":return T("请先进入出发星球，再从该国派遣真实居民。","Visit the source planet before deploying residents.");
                case "dock":return T("船坞物资不足，请核对钢材、零件、火箭、推进剂与气体。","Check steel, parts, rocket, fuel and gas stocks.");
                case "metal":return T("升级所需的钢材或零件不足。","Not enough steel or parts.");
                case "max":return T("行星防空已满级。","Planetary defence is at maximum level.");
                case "save":return T("无法保存出征名单，发射已回滚。","Manifest could not be saved. Launch rolled back.");
                default:return T("该操作目前不可用。","This order is unavailable.");
            }
        }
    }
}

