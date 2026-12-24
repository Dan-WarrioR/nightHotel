using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public static class DialogueLocalization
    {
        [Serializable]
        public sealed class CopiedText
        {
            [SerializeField] private List<string> localeCodes = new();
            [SerializeField] private List<string> values = new();

            public List<string> LocaleCodes => localeCodes;
            public List<string> Values => values;
        }

        public const string CollectionName = "Dialogues";
        private const string UndoName = "Edit Dialogue Text";

        public static string GetText(LocalizedString localizedString)
        {
            var table = FindProjectTable(FindCollection(localizedString));
            var entry = table ? table.GetEntryFromReference(localizedString.TableEntryReference) : null;
            return entry != null ? entry.Value ?? string.Empty : string.Empty;
        }

        public static string GetText(SerializedProperty localizedProperty)
        {
            return GetText((LocalizedString)localizedProperty.boxedValue);
        }

        public static void SetText(SerializedProperty localizedProperty, string key, string value)
        {
            var localizedString = (LocalizedString)localizedProperty.boxedValue;
            if (FindSharedEntry(localizedString, out _) == null)
            {
                localizedString = CreateEntry(localizedProperty, key);
            }

            var table = FindProjectTable(FindCollection(localizedString));
            if (!table)
            {
                Debug.LogError("The project locale has no table for this dialogue text.");
                return;
            }

            Undo.RecordObject(table, UndoName);
            table.AddEntryFromReference(localizedString.TableEntryReference, value);
            EditorUtility.SetDirty(table);
        }

        public static void Clear(SerializedProperty localizedProperty)
        {
            localizedProperty.boxedValue = new LocalizedString();
        }

        public static void RemoveOwnedEntries(SerializedProperty property, Type type, string ownedKeyPrefix)
        {
            foreach (var localizedProperty in DialogueFields.FindLocalizedStrings(property, type))
            {
                var sharedEntry = FindOwnedEntry((LocalizedString)localizedProperty.boxedValue, ownedKeyPrefix, out var collection);
                if (sharedEntry == null)
                {
                    continue;
                }

                RecordCollection(collection);
                collection.RemoveEntry(sharedEntry.Id);
            }
        }

        public static List<CopiedText> CopyOwnedTexts(SerializedProperty nodeProperty, string ownedKeyPrefix)
        {
            var copiedTexts = new List<CopiedText>();
            foreach (var localizedProperty in DialogueFields.FindLocalizedStrings(nodeProperty, nodeProperty.managedReferenceValue.GetType()))
            {
                var copiedText = new CopiedText();
                var sharedEntry = FindOwnedEntry((LocalizedString)localizedProperty.boxedValue, ownedKeyPrefix, out var collection);
                if (sharedEntry != null)
                {
                    foreach (var table in collection.StringTables)
                    {
                        var entry = table.GetEntry(sharedEntry.Id);
                        if (entry != null)
                        {
                            copiedText.LocaleCodes.Add(table.LocaleIdentifier.Code);
                            copiedText.Values.Add(entry.Value);
                        }
                    }
                }

                copiedTexts.Add(copiedText);
            }

            return copiedTexts;
        }

        public static void PasteTexts(SerializedProperty nodeProperty, IReadOnlyList<CopiedText> copiedTexts, string key)
        {
            int textIndex = 0;
            foreach (var localizedProperty in DialogueFields.FindLocalizedStrings(nodeProperty, nodeProperty.managedReferenceValue.GetType()))
            {
                var copiedText = textIndex < copiedTexts.Count ? copiedTexts[textIndex] : null;
                textIndex++;
                if (copiedText == null || copiedText.Values.Count == 0)
                {
                    continue;
                }

                var localizedString = CreateEntry(localizedProperty, key);
                var collection = FindCollection(localizedString);
                for (int valueIndex = 0; valueIndex < copiedText.Values.Count; valueIndex++)
                {
                    if (collection.GetTable(copiedText.LocaleCodes[valueIndex]) is StringTable table)
                    {
                        Undo.RecordObject(table, UndoName);
                        table.AddEntryFromReference(localizedString.TableEntryReference, copiedText.Values[valueIndex]);
                        EditorUtility.SetDirty(table);
                    }
                }
            }
        }

        private static LocalizedString CreateEntry(SerializedProperty localizedProperty, string key)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(CollectionName);
            Undo.RecordObject(collection.SharedData, UndoName);
            string uniqueKey = key;
            for (int suffix = 2; collection.SharedData.Contains(uniqueKey); suffix++)
            {
                uniqueKey = $"{key}_{suffix}";
            }

            var sharedEntry = collection.SharedData.AddKey(uniqueKey);
            EditorUtility.SetDirty(collection.SharedData);
            var localizedString = new LocalizedString(collection.SharedData.TableCollectionNameGuid, sharedEntry.Id);
            localizedProperty.boxedValue = localizedString;
            localizedProperty.serializedObject.ApplyModifiedProperties();
            return localizedString;
        }

        private static StringTableCollection FindCollection(LocalizedString localizedString)
        {
            return localizedString.IsEmpty ? null : LocalizationEditorSettings.GetStringTableCollection(localizedString.TableReference);
        }

        private static SharedTableData.SharedTableEntry FindSharedEntry(LocalizedString localizedString, out StringTableCollection collection)
        {
            collection = FindCollection(localizedString);
            return collection ? collection.SharedData.GetEntryFromReference(localizedString.TableEntryReference) : null;
        }

        private static SharedTableData.SharedTableEntry FindOwnedEntry(LocalizedString localizedString, string ownedKeyPrefix, out StringTableCollection collection)
        {
            var sharedEntry = FindSharedEntry(localizedString, out collection);
            bool isOwned = sharedEntry != null && collection.TableCollectionName == CollectionName && sharedEntry.Key.StartsWith(ownedKeyPrefix, StringComparison.Ordinal);
            return isOwned ? sharedEntry : null;
        }

        private static StringTable FindProjectTable(StringTableCollection collection)
        {
            var projectLocale = LocalizationSettings.ProjectLocale;
            return collection && projectLocale ? collection.GetTable(projectLocale.Identifier) as StringTable : null;
        }

        private static void RecordCollection(StringTableCollection collection)
        {
            Undo.RecordObject(collection.SharedData, UndoName);
            EditorUtility.SetDirty(collection.SharedData);
            foreach (var table in collection.StringTables)
            {
                Undo.RecordObject(table, UndoName);
                EditorUtility.SetDirty(table);
            }
        }
    }
}
