using MegaCrit.Sts2.Core.Localization;
namespace Ronova.Game;

// Combat statuses describe current effects, never hypothetical card upgrades.
internal static class CurrentPowerDescriptions
{
    internal static string SmartKey(PowerModel power)=>power.Description.LocEntryKey.Replace(".description",".smartDescription",StringComparison.Ordinal);
    internal static LocString Gift(BreachGiftPower power)=>new("powers",power.Id.Entry+(power.IsMutable&&power.Amount>=2?".withDraw.description":".description"));
    internal static LocString Form(DeathNeverHappenedPower power)=>new("powers",power.Id.Entry+(power.IsMutable&&power.Amount>=2?".withContracts.description":".description"));
    internal static LocString Setup(DeathSetupPower power)
    {
        int cards=power.IsMutable?power.Amount:1;
        var text=new LocString("powers",power.Id.Entry+".description");
        text.Add("Cards",cards);return text;
    }
    internal static LocString Boundary(LifeDeathBoundaryPower power)
    {
        int cards=power.IsMutable?power.Amount:1;
        int chosen=power.IsMutable&&power.Owner?.Player is {} player?Math.Clamp(FinalMechanics.State(player).BoundaryUpgradedStacks,0,cards):0;
        int random=cards-chosen;
        var suffix=chosen==0?".description":random==0?".chosen.description":".mixed.description";
        var text=new LocString("powers",power.Id.Entry+suffix);
        text.Add("Chosen",chosen);text.Add("Random",random);return text;
    }
    internal static LocString Requiem(RequiemPower power)
    {
        int cards=power.IsMutable?power.Amount:1;
        int discounted=power.IsMutable&&power.Owner?.Player is {} player?Math.Clamp(FinalMechanics.State(player).RequiemUpgradedStacks,0,cards):0;
        var text=new LocString("powers",power.Id.Entry+(discounted>0?".withDiscount.description":".description"));
        text.Add("Cards",cards);text.Add("Discounted",discounted);return text;
    }
}

// Native smart hovers format DynamicVars separately from Description. Evaluate
// those values on demand using the same current-state description snapshot.
#if STS2_API1130
internal sealed class CurrentStatusVar(string name) : LivePowerDisplayVar(name)
{
    protected override decimal CurrentValue
        =>_owner is PowerModel power&&power.Description.Variables.TryGetValue(Name,out var value)?Convert.ToDecimal(value):0;
}

// 0.113 converts PreviewValue through nonvirtual IConvertible methods. Remap
// that interface in these live variables so native formatters still read the
// current power snapshot, rather than the zero supplied by the constructor.
public abstract class LivePowerDisplayVar(string name) : DynamicVar(name,0),IConvertible
{
    protected abstract decimal CurrentValue { get; }
    private DynamicVar Snapshot(){BaseValue=CurrentValue;return this;}
    public override void SetOwner(AbstractModel owner){base.SetOwner(owner);Snapshot();}
    public override string ToString()=>Snapshot().ToString(System.Globalization.CultureInfo.InvariantCulture);
    TypeCode IConvertible.GetTypeCode()=>TypeCode.Object;
    bool IConvertible.ToBoolean(IFormatProvider? provider)=>Snapshot().ToBoolean(provider);
    byte IConvertible.ToByte(IFormatProvider? provider)=>Snapshot().ToByte(provider);
    char IConvertible.ToChar(IFormatProvider? provider)=>Snapshot().ToChar(provider);
    DateTime IConvertible.ToDateTime(IFormatProvider? provider)=>Snapshot().ToDateTime(provider);
    decimal IConvertible.ToDecimal(IFormatProvider? provider)=>Snapshot().ToDecimal(provider);
    double IConvertible.ToDouble(IFormatProvider? provider)=>Snapshot().ToDouble(provider);
    short IConvertible.ToInt16(IFormatProvider? provider)=>Snapshot().ToInt16(provider);
    int IConvertible.ToInt32(IFormatProvider? provider)=>Snapshot().ToInt32(provider);
    long IConvertible.ToInt64(IFormatProvider? provider)=>Snapshot().ToInt64(provider);
    sbyte IConvertible.ToSByte(IFormatProvider? provider)=>Snapshot().ToSByte(provider);
    float IConvertible.ToSingle(IFormatProvider? provider)=>Snapshot().ToSingle(provider);
    string IConvertible.ToString(IFormatProvider? provider)=>Snapshot().ToString(provider);
    object IConvertible.ToType(Type conversionType,IFormatProvider? provider)=>Snapshot().ToType(conversionType,provider);
    ushort IConvertible.ToUInt16(IFormatProvider? provider)=>Snapshot().ToUInt16(provider);
    uint IConvertible.ToUInt32(IFormatProvider? provider)=>Snapshot().ToUInt32(provider);
    ulong IConvertible.ToUInt64(IFormatProvider? provider)=>Snapshot().ToUInt64(provider);
}
#else
internal sealed class CurrentStatusVar(string name) : DynamicVar(name,0)
{
    protected override decimal GetBaseValueForIConvertible()
    {
        if(_owner is PowerModel power&&power.Description.Variables.TryGetValue(Name,out var value))return Convert.ToDecimal(value);
        return 0;
    }
    public override string ToString()=>GetBaseValueForIConvertible().ToString(System.Globalization.CultureInfo.InvariantCulture);
}
#endif
