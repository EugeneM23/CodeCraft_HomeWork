namespace Game
{
    /// <summary>
    /// Going round a list: an index that wraps past the end. Stateless; for presets, palettes, anything picked in turn.
    /// </summary>
    public static class CycleUseCase
    {
        /// <summary>The item at <paramref name="index"/>, round and round; default with no items.</summary>
        public static T At<T>(T[] items, int index) =>
            items != null && items.Length > 0 ? items[index % items.Length] : default;

        /// <summary>The index after <paramref name="index"/> among <paramref name="count"/>, round and round; unchanged with none.</summary>
        public static int Next(int index, int count) => count > 0 ? (index + 1) % count : index;
    }
}
