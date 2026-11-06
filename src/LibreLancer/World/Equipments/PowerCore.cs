using LibreLancer.Data.GameData.Items;
using LibreLancer.World.Components;

namespace LibreLancer.World.Equipments;

public class PowerCore(GameObject parent, Hardpoint? attachment, PowerEquipment equipment, EquipmentType type)
    : EquipmentObject<PowerEquipment>(parent, attachment, equipment, type, true, false)
{
    public float CurrentThrustCapacity = equipment.Def.ThrustCapacity;
    public float CurrentEnergy = equipment.Def.Capacity;

    public override void OnUpdate(double delta, GameWorld world)
    {
        float runningChargeTotal = Equipment.Def.ChargeRate;

        var shields = parent.EquipmentOfType<Shield>();
        foreach (var shield in shields)
        {
            runningChargeTotal -= shield.Equipment.Def.ConstantPowerDraw;
            if (!shield.IsOnline)
            {
                runningChargeTotal -= shield.Equipment.Def.RebuildPowerDraw;
            }
        }

        CurrentEnergy += (float)(delta * runningChargeTotal);
        CurrentEnergy = MathHelper.Clamp(CurrentEnergy, 0, Equipment.Def.Capacity);
    }
}
