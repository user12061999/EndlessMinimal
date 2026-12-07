using System;

namespace BerserkIdle.Equipment
{
    [Serializable]
    public sealed class EquipmentLoadout
    {
        // Slots follow EquipmentSlot's saved order. Empty IDs deliberately leave a slot unequipped.
        public string[] itemIds;

        public EquipmentLoadout Copy() => new EquipmentLoadout { itemIds = itemIds == null ? null : (string[])itemIds.Clone() };
    }

    public static class EquipmentLoadouts
    {
        public const int Count = 2;
        public const int SlotCount = 5;
        public static bool IsValid(int index) => index >= 0 && index < Count;
        public static string Name(int index) => index == 0 ? "FARM" : index == 1 ? "BOSS" : "";
    }
}
