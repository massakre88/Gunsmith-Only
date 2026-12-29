using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Tables;
namespace GunsmithOnly;
[Injectable(TypePriority=OnLoadOrder.PostLoad+100)]
public sealed class Mod(TemplateTable templates, LocaleTable locales, ISptLogger<Mod> logger):IOnLoad
{
    private bool applied;
    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if(applied) return;
        try
        {
            var dir=Path.GetDirectoryName(typeof(Mod).Assembly.Location)!;
            var settings=Settings.Parse(await File.ReadAllTextAsync(Path.Combine(dir,"config.json"),cancellationToken));
            if(!settings.Enabled){logger.Info("[Gunsmith Only] Disabled.");return;}
            var changes=new List<Change>();
            int skipped=0;
            foreach(var q in templates.Quests.Values.Where(q=>Adjuster.GunsmithIds.Contains(q.Id.ToString())))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var change=Adjuster.Prepare(q,templates.Items,settings);
                if(change==null){skipped++;if(settings.VerboseLogging)logger.Warning($"[Gunsmith Only] Skipped {q.Id}: existing counter or unrecognized conditions.");continue;}
                changes.Add(change);
                if(settings.VerboseLogging)logger.Info($"[Gunsmith Only] Prepared {q.Id}: {settings.Kills} kills.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            var objectives=changes.SelectMany(c=>c.Objectives).ToArray();
            // The server lazily loads locales. Register only our new objective keys.
            foreach(var (language,lazy) in locales.Global)
                lazy.AddTransformer(db=>{if(db!=null)Adjuster.Localize(db,language,objectives,templates.Items);return db;});
            foreach(var c in changes)Adjuster.Apply(c);
            applied=true;
            logger.Success($"[Gunsmith Only] Updated {changes.Count} quests; {skipped} skipped. {settings.Kills} kills, {(settings.ReplaceTask?"replace":"both")}.");
        }
        catch(OperationCanceledException){throw;}
        catch(Exception ex){logger.Error("[Gunsmith Only] Could not apply settings; check config.json.",ex);}
    }
}
