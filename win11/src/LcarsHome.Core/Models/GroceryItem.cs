namespace LcarsHome.Core.Models;

/// <summary>An entry on the shopping list.</summary>
public sealed record GroceryItem(string Name, int Count);

/// <summary>Something bought before, used for quick-add suggestions.</summary>
public sealed record GrocerySuggestion(string Name, int TimesUsed, DateTime LastUsed);
