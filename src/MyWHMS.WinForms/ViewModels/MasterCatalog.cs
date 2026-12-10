using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class MasterCatalog
{
    private readonly Dictionary<int, string[]> records = new();

    public MasterCatalog(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
            records.Add(i + 1, new[] { names[i] });
    }

    internal IEnumerable<KeyValuePair<int, string>> Records =>
        records.Select(pair => new KeyValuePair<int, string>(pair.Key, pair.Value[0]));

    internal MasterEdit Open(int id) => new(id, records[id]);

    internal bool Save(MasterEdit edit)
    {
        if (string.IsNullOrWhiteSpace(edit.Name)) return false;
        records[edit.Id] = edit.Accept();
        return true;
    }
}

internal sealed class MasterEdit : ObservableObject
{
    private string[] original;
    private readonly string[] fields;

    internal MasterEdit(int id, string[] record)
    {
        Id = id;
        fields = Enumerable.Repeat(string.Empty, 14).ToArray();
        record.CopyTo(fields, 0);
        original = fields.ToArray();
    }

    internal int Id { get; }
    internal string Name { get => this[0]; set => this[0] = value; }
    internal bool IsDirty => !fields.SequenceEqual(original);
    internal string this[int index]
    {
        get => fields[index];
        set
        {
            if (SetProperty(ref fields[index], value)) OnPropertyChanged(nameof(IsDirty));
        }
    }

    internal string[] Accept()
    {
        original = fields.ToArray();
        OnPropertyChanged(nameof(IsDirty));
        return original;
    }
}
