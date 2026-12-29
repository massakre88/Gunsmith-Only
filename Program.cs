using GunsmithOnly;
using Settings=GunsmithOnly.Settings;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Json;
using SPTarkov.Server.Core.Utils;
using System.Text.Json;

void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
MongoId Id(string s)=>new(s);
var weapon=Id("123456789012345678901234");
var category=Id("123456789012345678901235");
var item=new TemplateItem{Id=weapon,Type="Item",Parent=category,Name="Test weapon",Properties=new TemplateItemProperties{Name="Test weapon"}};
var items=new Dictionary<MongoId,TemplateItem>{[weapon]=item,[category]=new TemplateItem{Id=category,Type="Node",Properties=new TemplateItemProperties(),Parent=Id(BaseClasses.WEAPON.ToString())}};
Quest Make(string questId, string type="WeaponAssembly")=>new Quest {
 Id=Id(questId),CanShowNotificationsInGame=true,Description="",FailMessageText="",Note="",Location="",Image="",IsKey=false,Restartable=false,InstantComplete=false,SecretQuest=false,StartedMessageText="",SuccessMessageText="",DeclinePlayerMessage="",CompletePlayerMessage="",Status=default,ChangeQuestMessageText="",Side="Pmc",ProgressSource="",RankingModes=[],GameModes=[],ArenaLocations=[],TraderId=Id(Traders.MECHANIC.ToString()),Type=QuestTypeEnum.WeaponAssembly,
 Conditions=new QuestConditionTypes{Fail=[],AvailableForStart=[new QuestCondition{DynamicLocale=false,Id=Id("123456789012345678901236"),ConditionType="Level",Value=10}],AvailableForFinish=[new QuestCondition{DynamicLocale=false,Id=Id("123456789012345678901237"),ConditionType=type,Index=0,Target=new ListOrT<string>([weapon.ToString()],null),Value=1,VisibilityConditions=[]}]},
 Rewards=new Dictionary<string,List<Reward>>{["Success"]=[]},Name="Synthetic fixture"
};
var cfg=Settings.Parse(File.ReadAllText(args[0]));
var m=new Metadata();Check(m.Version.ToString()=="1.0.0"&&m.ModGuid=="local.gunsmithonly.spt5","server identity");
var sem=new SPTarkov.Common.Semver.Implementations.SemanticVersioningSemVer();
Check(sem.Satisfies(new SemanticVersioning.Version("5.0.1"),m.SptVersion)&&!sem.Satisfies(new SemanticVersioning.Version("5.0.0"),m.SptVersion),"SPT version exact");
Check(Adjuster.GunsmithIds.Count==26,"26 API Gunsmith IDs");
Check(cfg.Enabled&&cfg.ReplaceTask&&cfg.Kills==10&&!cfg.VerboseLogging,"default settings");
foreach(var id in Adjuster.GunsmithIds)
 Check(Adjuster.Prepare(Make(id),items,cfg)!=null,"allowlisted "+id);
var q=Make(QuestTpl.GUNSMITH_MP_133.ToString());
var rewards=q.Rewards;var unlock=q.Conditions.AvailableForStart;var original=q.Conditions.AvailableForFinish;
var change=Adjuster.Prepare(q,items,cfg)!;
Check(ReferenceEquals(q.Conditions.AvailableForFinish,original),"prepare is nonmutating");
Check(change.Conditions.Count==1&&change.Conditions[0].ConditionType=="CounterCreator","replace only weapon objective");
var outer=change.Conditions[0];var kill=outer.Counter!.Conditions!.Single();
Check(outer.Value==10&&outer.Type=="Elimination"&&kill.Value is int n&&n==1,"correct outer and inner counts");
Check(kill.ConditionType=="Kills"&&kill.Target!.Item=="Any"&&kill.Weapon!.SetEquals([weapon.ToString()]),"kill target and exact weapon");
Check(kill.WeaponModsInclusive!.Count()==0&&kill.WeaponModsExclusive!.Count()==0&&kill.SavageRole!.Count==0&&kill.ResetOnSessionEnd==false,"no attachment restrictions; accumulates across raids");
Check(outer.Id.ToString()!=original[0].Id.ToString()&&outer.Id.ToString()!=outer.Counter.Id&&kill.Id.ToString()!=outer.Counter.Id,"distinct stable IDs");
Check(Adjuster.Prepare(q,items,cfg)!.Conditions[0].Id.Equals(outer.Id),"deterministic ID");
Adjuster.Apply(change);
Check(ReferenceEquals(rewards,q.Rewards)&&ReferenceEquals(unlock,q.Conditions.AvailableForStart),"reward and unlock references unchanged");
Check(q.Type==QuestTypeEnum.Elimination,"replace weapon assembly presentation");
Check(Adjuster.Prepare(q,items,cfg)==null,"no duplicate counter");
var both=Make(QuestTpl.GUNSMITH_MP_133.ToString());
var before=both.Conditions.AvailableForFinish[0];
var bothChange=Adjuster.Prepare(both,items,cfg with{ReplaceTask=false,Kills=3})!;
Check(bothChange.Conditions.Count==2&&ReferenceEquals(bothChange.Conditions[0],before)&&bothChange.Conditions[1].Value==3&&bothChange.Type==QuestTypeEnum.WeaponAssembly,"both mode preserves original condition");
Check(Adjuster.Prepare(Make("123456789012345678901299"),items,cfg)==null,"non-Gunsmith unchanged");
Check(Adjuster.Prepare(Make(QuestTpl.GUNSMITH_MP_133.ToString()),items,cfg with{Enabled=false})==null,"disabled unchanged");
Check(Adjuster.Prepare(Make(QuestTpl.GUNSMITH_MP_133.ToString()),new(),cfg)==null,"unknown weapon fails closed");
Check(Adjuster.Prepare(Make(QuestTpl.GUNSMITH_MP_133.ToString(),"FindItem"),items,cfg)==null,"unsupported condition fails closed");
var differentTrader=Make(QuestTpl.GUNSMITH_MP_133.ToString());differentTrader.TraderId=Id(Traders.PRAPOR.ToString());
Check(Adjuster.Prepare(differentTrader,items,cfg)==null,"other trader unchanged");
var dependent=Make(QuestTpl.GUNSMITH_MP_133.ToString());dependent.Conditions.AvailableForFinish[0].ParentId="parent";
Check(Adjuster.Prepare(dependent,items,cfg)==null,"dependent condition skipped");
var handover=Make(QuestTpl.GUNSMITH_MP_133.ToString(),"HandoverItem");
Check(Adjuster.Prepare(handover,items,cfg)!=null,"weapon handover supported");
var extra=Make(QuestTpl.GUNSMITH_MP_133.ToString());var extraCondition=new QuestCondition{DynamicLocale=false,Id=Id("123456789012345678901238"),ConditionType="FindItem"};extra.Conditions.AvailableForFinish.Add(extraCondition);
Check(Adjuster.Prepare(extra,items,cfg)!.Conditions.Contains(extraCondition),"unrelated finish objective preserved");
var locale=new GlobalLocaleDictionary{[weapon+" Name"]="Arma teste",["other"]="untouched"};
Adjuster.Localize(locale,"pt",change.Objectives,items);Check(locale[outer.Id.ToString()].Contains("Arma teste")&&locale[outer.Id.ToString()].Contains("10")&&locale["other"]=="untouched","PT objective localization");
var lazy=new LazyLoad<GlobalLocaleDictionary>(()=>new GlobalLocaleDictionary(),true);
lazy.AddTransformer(db=>{if(db!=null)Adjuster.Localize(db,"en",change.Objectives,items);return db;});
Check(lazy.Value![outer.Id.ToString()].Contains("10"),"SPT lazy localization works");
var loaded=new LazyLoad<GlobalLocaleDictionary>(()=>new GlobalLocaleDictionary(),true);_ = loaded.Value;
loaded.AddTransformer(db=>{if(db!=null)Adjuster.Localize(db,"en",change.Objectives,items);return db;});
Check(loaded.Value!.ContainsKey(outer.Id.ToString()),"already loaded locale updated");
var registratorType=typeof(Quest).Assembly.GetTypes().Single(t=>t.Name=="SptJsonConverterRegistrator");
var registrator=(IJsonConverterRegistrator)Activator.CreateInstance(registratorType)!;
var json=new JsonUtil([registrator]).Serialize(outer,false);
using(var doc=JsonDocument.Parse(json!)){
 var e=doc.RootElement;
 Check(e.GetProperty("conditionType").GetString()=="CounterCreator"&&e.GetProperty("value").GetDouble()==10,"serialized API outer condition");
 var k=e.GetProperty("counter").GetProperty("conditions")[0];
 Check(k.GetProperty("target").GetString()=="Any"&&k.GetProperty("weapon")[0].GetString()==weapon.ToString(),"serialized API kill condition");
}
bool Reject(string j){try{Settings.Parse(j);return false;}catch{return true;}}
Check(Reject("{\"kills\":0}")&&Reject("{\"kills\":1001}")&&Reject("{\"typo\":true}"),"invalid config rejected");
Console.WriteLine("ALL TESTS PASSED");
