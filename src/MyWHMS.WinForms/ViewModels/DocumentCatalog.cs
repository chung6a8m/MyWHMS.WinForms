using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MyWHMS.WinForms.ViewModels;

internal enum DocumentField { Id, Product, Unit, Quantity, Price, Title, Date, Lines }

internal static class DocumentSample
{
    private static readonly ResourceManager Resources = new("MyWHMS.WinForms.Views.DocumentStrings", typeof(DocumentSample).Assembly);
    public static string Text(string key) => Resources.GetString(key) ?? throw new MissingManifestResourceException(key);
    public static readonly CultureInfo Culture = new("vi-VN", false);

    public static IEnumerable<int> Choices(DocumentField field) => field switch
    {
        DocumentField.Product => new[] { 1, 2, 3 },
        DocumentField.Unit => new[] { 101, 102, 103 },
        _ => Array.Empty<int>()
    };

    public static string Label(DocumentField field, int? id) =>
        id.HasValue ? Text(field.ToString() + id.Value.ToString(CultureInfo.InvariantCulture)) : "";

    // The local sample bounds keep every product and sum exact within System.Decimal.
    public static decimal? Number(string input, bool allowZero)
    {
        if (Regex.IsMatch(input, @"\A[0-9]{1,9}(,[0-9]{1,4})?\z") &&
            decimal.TryParse(input, NumberStyles.AllowDecimalPoint, Culture, out var value) &&
            (allowZero || value > 0))
            return value;
        return null;
    }
}

internal sealed class DocumentLine
{
    public DocumentLine(int id) => Id = id;
    public int Id { get; }
    public int? ProductId { get; private set; }
    public int? UnitId { get; private set; }
    public string Quantity { get; set; } = "";
    public string Price { get; set; } = "";
    public decimal? Amount => DocumentSample.Number(Quantity, false) * DocumentSample.Number(Price, true);
    public DocumentLine Copy() => (DocumentLine)MemberwiseClone();

    public bool Select(DocumentField field, int id)
    {
        if (!DocumentSample.Choices(field).Contains(id)) return false;
        if (field == DocumentField.Product) ProductId = id;
        else UnitId = id;
        return true;
    }

    public bool Matches(DocumentLine saved) =>
        Id == saved.Id && ProductId == saved.ProductId && UnitId == saved.UnitId &&
        DocumentSample.Number(Quantity, false) == DocumentSample.Number(saved.Quantity, false) &&
        DocumentSample.Number(Price, true) == DocumentSample.Number(saved.Price, true);
}

internal sealed class DocumentDraft : ObservableObject
{
    public const int MaxLines = 500;
    private readonly List<DocumentLine> lines = new();
    private DocumentLine[] original = Array.Empty<DocumentLine>();
    private string originalTitle = "", originalDate = "";
    private string title = "", date = "";
    private int lastLineId;

    public int? Id { get; private set; }
    public string Title { get => title; set => SetProperty(ref title, value); }
    public string Date { get => date; set => SetProperty(ref date, value); }
    public IReadOnlyList<DocumentLine> Lines => lines;
    public bool IsDirty => Title != originalTitle || Date != originalDate ||
        lines.Count != original.Length || lines.Where((line, i) => !line.Matches(original[i])).Any();

    public decimal? Total
    {
        get
        {
            decimal? total = 0;
            foreach (var line in lines) total += line.Amount;
            return total;
        }
    }

    public DocumentLine Add()
    {
        if (lines.Count == MaxLines) throw new InvalidOperationException(DocumentSample.Text("Limit"));
        var line = new DocumentLine(checked(++lastLineId));
        lines.Add(line);
        return line;
    }

    public void Remove(DocumentLine line) => lines.Remove(line);

    public IEnumerable<(DocumentField Field, int? LineId)> Errors()
    {
        if (string.IsNullOrWhiteSpace(Title)) yield return (DocumentField.Title, null);
        if (!DateTime.TryParseExact(Date, "dd'/'MM'/'yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            yield return (DocumentField.Date, null);
        if (lines.Count == 0) yield return (DocumentField.Lines, null);
        foreach (var line in lines)
        {
            if (!line.ProductId.HasValue) yield return (DocumentField.Product, line.Id);
            if (!line.UnitId.HasValue) yield return (DocumentField.Unit, line.Id);
            if (!DocumentSample.Number(line.Quantity, false).HasValue) yield return (DocumentField.Quantity, line.Id);
            if (!DocumentSample.Number(line.Price, true).HasValue) yield return (DocumentField.Price, line.Id);
        }
    }

    public void Accept(int id)
    {
        Id = id;
        originalTitle = Title;
        originalDate = Date;
        original = lines.Select(line => line.Copy()).ToArray();
    }

    public DocumentDraft Copy()
    {
        var copy = new DocumentDraft { Title = Title, Date = Date, lastLineId = lastLineId };
        copy.lines.AddRange(lines.Select(line => line.Copy()));
        copy.Accept(Id!.Value);
        return copy;
    }
}

internal sealed class DocumentCatalog
{
    private readonly Dictionary<int, DocumentDraft> saved = new();

    public DocumentCatalog()
    {
        for (int i = 1; i <= 2; i++)
        {
            var draft = new DocumentDraft { Title = DocumentSample.Text("Seed" + i), Date = "10/12/2026" };
            var line = draft.Add();
            line.Select(DocumentField.Product, i);
            line.Select(DocumentField.Unit, 101);
            line.Quantity = "1";
            line.Price = "12500,50";
            Save(draft);
        }
    }

    public IEnumerable<KeyValuePair<int, string>> Documents =>
        saved.Select(pair => new KeyValuePair<int, string>(pair.Key, pair.Value.Title));

    public DocumentDraft Open(int? id) => id.HasValue ? saved[id.Value].Copy() : new DocumentDraft();

    public (DocumentField Field, int? LineId)? Save(DocumentDraft draft)
    {
        foreach (var error in draft.Errors()) return error;
        int id = draft.Id ?? checked(saved.Count + 1);
        draft.Accept(id);
        saved[id] = draft.Copy();
        return null;
    }
}
