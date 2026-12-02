using System.Text.Json;
using System.Text.Json.Serialization;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;

static class DefaultsRegression
{
    public static int Run()
    {
        var checks=0;
        void Check(bool value,string message) { if(!value)throw new Exception(message);++checks; }
        var options=new JsonSerializerOptions { IncludeFields=true };
        options.Converters.Add(new JsonStringEnumConverter());
        M12S2LindwurmConfig Load(string text)
        {
            using var doc=JsonDocument.Parse(text);
            var config=new M12S2LindwurmConfig();config.Deserialize(doc.RootElement,options);return config;
        }
        void Preferred(M12S2LindwurmConfig config)
        {
            Check(config.GetReplication1().IsCloneRelative,"Rep1 defaults to Clone Relative");
            Check(config.Rep2Strategy==Replication2Strategy.BananaCodex,"Rep2 defaults to Banana Codex");
            Check(config.GetReplication2().RelativeNorth==Clockspot.W,"Runtime default resolves the Banana Codex preset");
        }
        Preferred(new());Preferred(Load("{}"));
        Check(Load("{}").Rep2PersonalFocus,"Personal focus defaults on for existing configurations");
        Check(!Load("{\"Rep2PersonalFocus\":false}").Rep2PersonalFocus,"Full overview preference survives loading");
        var migrated=Load("{\"Rep1Strategy\":\"CloneRelative\",\"Rep2Strategy\":\"DN\"}");
        Preferred(migrated);
        Preferred(Load("{\"Rep1Strategy\":0,\"Rep2Strategy\":0,\"ReplicationDefaultsVersion\":0}"));
        Preferred(Load("{\"Rep1Strategy\":\"CloneRelative\",\"Rep2Strategy\":\"BananaCodex\"}"));
        Check(migrated.ReplicationDefaultsVersion==1,"Migration marker is set");
        migrated.Rep2Strategy=Replication2Strategy.DN;
        var roundTrip=Load(JsonSerializer.Serialize(migrated,options));
        Check(roundTrip.Rep2Strategy==Replication2Strategy.DN,"Manual override survives saving and reloading");
        var custom=Load("{\"Rep1Strategy\":\"Static\",\"Rep2Strategy\":\"DN\",\"IdyllicDreamAdjustToMistakes\":false}");
        Check(custom.GetReplication1().IsStatic&&custom.Rep2Strategy==Replication2Strategy.DN,"Custom legacy strategy combination is preserved");
        Check(!custom.IdyllicDreamAdjustToMistakes,"Unrelated mechanic option is preserved");
        return checks;
    }
}

namespace BossMod
{
    [AttributeUsage(AttributeTargets.Class)] public class ConfigDisplayAttribute:Attribute { public int Order{get;set;} public Type? Parent{get;set;} }
    [AttributeUsage(AttributeTargets.Field)] public class PropertyDisplayAttribute(string text):Attribute;
    [AttributeUsage(AttributeTargets.Field)] public class GroupDetailsAttribute(string[] labels):Attribute;
    public class DawntrailConfig;
    public abstract class ConfigNode
    {
        public virtual void Deserialize(JsonElement json,JsonSerializerOptions options)
        {
            foreach(var property in json.EnumerateObject())
                if(GetType().GetField(property.Name) is {} field)
                    field.SetValue(this,JsonSerializer.Deserialize(property.Value,field.FieldType,options));
        }
    }
    public static class AngleExtensions { public static Angle Degrees(int value)=>new(value*MathF.PI/180); }
}
