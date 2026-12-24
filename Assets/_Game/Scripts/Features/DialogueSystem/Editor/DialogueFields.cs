using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public static class DialogueFields
    {
        private const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static IEnumerable<(FieldInfo Field, SerializedProperty Property)> Enumerate(SerializedProperty parent, Type type)
        {
            var hierarchy = new Stack<Type>();
            for (var current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                hierarchy.Push(current);
            }

            foreach (var current in hierarchy)
            {
                foreach (var field in current.GetFields(FieldFlags))
                {
                    var property = field.IsPublic || field.IsDefined(typeof(SerializeField)) ? parent.FindPropertyRelative(field.Name) : null;
                    if (property != null)
                    {
                        yield return (field, property);
                    }
                }
            }
        }

        public static bool IsList(FieldInfo field)
        {
            return field.FieldType != typeof(string) && typeof(IList).IsAssignableFrom(field.FieldType);
        }

        public static Type GetElementType(FieldInfo field)
        {
            return field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType.GetGenericArguments()[0];
        }

        public static IEnumerable<SerializedProperty> FindLocalizedStrings(SerializedProperty parent, Type type)
        {
            foreach (var (field, property) in Enumerate(parent, type))
            {
                if (field.FieldType == typeof(LocalizedString))
                {
                    yield return property;
                }
                else if (IsList(field))
                {
                    for (int elementIndex = 0; elementIndex < property.arraySize; elementIndex++)
                    {
                        foreach (var nestedProperty in FindLocalizedStrings(property.GetArrayElementAtIndex(elementIndex), GetElementType(field)))
                        {
                            yield return nestedProperty;
                        }
                    }
                }
            }
        }
    }
}
