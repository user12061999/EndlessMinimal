using System;

namespace BerserkIdle.Equipment
{
    public static class EquipmentSearch
    {
        public const int MaxQueryLength = 64;

        public static string[] Terms(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
            if (query.Length > MaxQueryLength) query = query.Substring(0, MaxQueryLength);
            return query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool Matches(EquipmentDataSO item, string[] terms)
        {
            if (item == null) return false;
            if (terms == null || terms.Length == 0) return true;
            string slot = item.slot == EquipmentSlot.Outfit ? "armor outfit"
                : item.slot == EquipmentSlot.Headgear ? "headgear helmet helmets"
                : item.slot == EquipmentSlot.Shield ? "shield shields accessory accessories" : item.slot.ToString();
            string quality = item.rarity.ToString();
            foreach (string term in terms)
                if (!Contains(item.DisplayName, term) && !Contains(item.CategoryName, term)
                    && !Contains(slot, term) && !Contains(quality, term)) return false;
            return true;
        }

        private static bool Contains(string value, string term) => string.IsNullOrEmpty(term)
            || value != null && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
