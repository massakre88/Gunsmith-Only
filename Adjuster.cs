using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Json;
namespace GunsmithOnly;
public sealed record Objective(string Id, string[] Weapons, int Kills);
public sealed record Change(Quest Quest, List<QuestCondition> Conditions, QuestTypeEnum Type, List<Objective> Objectives);
public static class Adjuster
{
    // Use only IDs present in the exact SPT 5.0.1 API, never all Mechanic quests.
    public static readonly HashSet<string> GunsmithIds = typeof(QuestTpl)
        .GetFields(BindingFlags.Public|BindingFlags.Static)
        .Where(f=>f.Name.StartsWith("GUNSMITH_",StringComparison.Ordinal))
        .Select(f=>f.GetValue(null)!.ToString()!).ToHashSet(StringComparer.Ordinal);

    public static string StableId(string questId,string sourceId,string kind) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"local.gunsmithonly.spt5:{questId}:{sourceId}:{kind}")))[..24].ToLowerInvariant();

    private static bool IsWeapon(string id, Dictionary<MongoId,TemplateItem> items)
    {
        if(!MongoId.IsValidMongoId(id)) return false;
        var current=new MongoId(id);
        var visited=new HashSet<MongoId>();
        if(!items.TryGetValue(current,out var tpl)||tpl.Type!="Item") return false;
        while(visited.Add(current))
        {
            if(current.ToString()==BaseClasses.WEAPON.ToString()) return true;
            if(!items.TryGetValue(current,out var item)||item.Parent.IsEmpty) return false;
            current=item.Parent;
        }
        return false;
    }
    private static string[] Weapons(QuestCondition c) =>
        (c.Target?.List ?? (c.Target?.Item is string id ? [id] : [])).Distinct(StringComparer.Ordinal).ToArray();

    public static Change? Prepare(Quest q, Dictionary<MongoId,TemplateItem> items, Settings settings)
    {
        if(!settings.Enabled || !GunsmithIds.Contains(q.Id.ToString()) || q.TraderId.ToString()!=Traders.MECHANIC.ToString()) return null;
        var finish=q.Conditions?.AvailableForFinish;
        if(finish==null||finish.Count==0) return null;
        // Never stack on another mod's counter or duplicate ours on a second load.
        if(finish.Any(c=>c.ConditionType=="CounterCreator" && c.Counter?.Conditions?.Any(k=>k.ConditionType=="Kills")==true)) return null;
        // Conservative guard: do not invalidate dependencies or optional visibility rules.
        if(finish.Any(c=>!string.IsNullOrEmpty(c.ParentId)||c.VisibilityConditions?.Count>0)) return null;
        var candidates=finish.Where(c=>c.ConditionType is "WeaponAssembly" or "HandoverItem").ToList();
        if(candidates.Count==0) return null;
        var planned=new List<QuestCondition>();
        var objectives=new List<Objective>();
        int nextIndex=finish.Max(c=>c.Index??0)+1;
        foreach(var c in finish)
        {
            if(!candidates.Contains(c)) { planned.Add(c);continue; }
            var weapons=Weapons(c);
            if(weapons.Length==0||weapons.Any(w=>!IsWeapon(w,items))) return null;
            if(c.Id.IsEmpty) return null;
            var id=StableId(q.Id.ToString(),c.Id.ToString(),"objective");
            var innerId=StableId(q.Id.ToString(),c.Id.ToString(),"kills");
            var counterId=StableId(q.Id.ToString(),c.Id.ToString(),"counter");
            if(finish.Any(x=>x.Id.ToString()==id)||objectives.Any(x=>x.Id==id)) return null;
            if(!settings.ReplaceTask) planned.Add(c);
            planned.Add(new QuestCondition {
                Id=new MongoId(id), ConditionType="CounterCreator", Type="Elimination",
                Index=settings.ReplaceTask?c.Index??0:nextIndex++, Value=settings.Kills,
                CompleteInSeconds=0, DoNotResetIfCounterCompleted=false, DynamicLocale=false,
                GlobalQuestCounterId="", ParentId="", IsNecessary=false, IsResetOnConditionFailed=false,
                OneSessionOnly=false, VisibilityConditions=[],
                Counter=new QuestConditionCounter { Id=counterId, Conditions=[new QuestConditionCounterCondition {
                    Id=new MongoId(innerId), ConditionType="Kills", CompareMethod=">=", Value=1,
                    Target=new ListOrT<string>(null,"Any"), DynamicLocale=false, Weapon=weapons.ToHashSet(),
                    BodyPart=[], Daytime=new DaytimeCounter{From=0,To=0}, Distance=new CounterConditionDistance{CompareMethod=">=",Value=0},
                    EnemyEquipmentExclusive=[], EnemyEquipmentInclusive=[], EnemyHealthEffects=[], EnemyHealthBuffs=[],
                    ResetOnSessionEnd=false, SavageRole=[], WeaponCaliber=[], WeaponModsInclusive=[], WeaponModsExclusive=[]
                }]}
            });
            objectives.Add(new Objective(id,weapons,settings.Kills));
        }
        // WeaponAssembly is a presentation/type hint; use Elimination only when all finish objectives were replaced.
        var type=settings.ReplaceTask && candidates.Count==finish.Count && q.Type==QuestTypeEnum.WeaponAssembly ? QuestTypeEnum.Elimination:q.Type;
        return new Change(q,planned,type,objectives);
    }
    public static void Apply(Change c)
    {
        c.Quest.Conditions.AvailableForFinish=c.Conditions;
        c.Quest.Type=c.Type;
    }
    public static void Localize(GlobalLocaleDictionary db,string lang,IEnumerable<Objective> objectives,Dictionary<MongoId,TemplateItem> items)
    {
        foreach(var o in objectives)
        {
            var names=o.Weapons.Select(w=>db.TryGetValue(w+" Name",out var name)&&!string.IsNullOrWhiteSpace(name)?name:
                items.TryGetValue(new MongoId(w),out var t)?t.Properties?.Name??t.Name??w:w);
            var label=string.Join(" / ",names);
            db[o.Id]=lang.StartsWith("pt",StringComparison.OrdinalIgnoreCase)?
                $"Elimina {o.Kills} inimigos com {label} (qualquer configuração de acessórios)":
                $"Eliminate {o.Kills} enemies using {label} (any attachments)";
        }
    }
}
