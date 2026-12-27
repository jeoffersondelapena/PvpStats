using LiteDB;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Fork;

/// <summary>A table stored as a whole each time. Where it already says the same, whatever the ids and the order, nothing is written.</summary>
internal static class WholeList {
    internal static bool Replace<T>(ILiteDatabase database, string table, IEnumerable<T> rows) {
        var list = rows.ToList();
        var changed = false;
        MatchFields.InOneGo(database, () => {
            changed = !Said(database.GetCollection(table).FindAll()).SequenceEqual(Said(list.Select(row => database.Mapper.ToDocument(row))));
            if(changed) {
                // typed: only then does LiteDB give a row without an id one
                var typed = database.GetCollection<T>(table);
                typed.DeleteAll();
                typed.Insert(list);
            }
        });
        return changed;
    }

    private static List<string> Said(IEnumerable<BsonDocument> documents)
        => documents.Select(document => string.Join("\n", document.Where(field => field.Key != "_id").OrderBy(field => field.Key, StringComparer.Ordinal).Select(field => $"{field.Key}={Said(field.Value)}")))
            .Order(StringComparer.Ordinal).ToList();

    private static string Said(BsonValue value)
        => value.IsArray ? string.Join(",", value.AsArray.Select(one => one.ToString()).Order(StringComparer.Ordinal)) : value.ToString();
}
