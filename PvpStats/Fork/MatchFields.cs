using LiteDB;
using System;
using System.Collections.Generic;

namespace PvpStats.Fork;

/// <summary>Writes to single fields of a match: a whole-document write from a stale copy would undo another window's edit.</summary>
internal static class MatchFields {
    internal static void Copy<T>(T from, T to, params string[] fields) where T : class {
        foreach(var field in fields) {
            var property = typeof(T).GetProperty(field) ?? from.GetType().GetProperty(field)
                ?? throw new ArgumentException($"No property {field} on {from.GetType().Name}.", nameof(fields));
            property.SetValue(to, property.GetValue(from));
        }
    }

    internal static void Write<T>(ILiteDatabase database, string table, IEnumerable<T> matches, Func<T, BsonValue> id, params string[] fields) {
        InOneGo(database, () => {
            var documents = database.GetCollection(table);
            foreach(var match in matches) {
                var stored = documents.FindById(id(match));
                if(stored != null) {
                    Merge(stored, database.Mapper.ToDocument(match), fields);
                    documents.Update(stored);
                }
            }
        });
    }

    // one transaction: in shared mode no other game window gets in between its steps
    internal static void InOneGo(ILiteDatabase database, Action steps) {
        database.BeginTrans();
        try {
            steps();
            database.Commit();
        } catch {
            database.Rollback();
            throw;
        }
    }

    internal static void Merge(BsonDocument stored, BsonDocument mine, params string[] fields) {
        foreach(var field in fields) {
            if(field is "Id" or "_id") {
                throw new ArgumentException("The id of a match is not a field to write.", nameof(fields));
            }
            // a property that is null is left out of the mapped document
            stored[field] = mine.TryGetValue(field, out var value) ? value : BsonValue.Null;
        }
    }
}
