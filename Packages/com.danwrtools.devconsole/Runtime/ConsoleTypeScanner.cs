using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DanWRTools.DevConsole
{
    internal static class ConsoleTypeScanner
    {
        private const BindingFlags InstanceConstructorFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static IEnumerable<Type> FindConcreteTypes(Type baseType)
        {
            Assembly packageAssembly = baseType.Assembly;
            string packageAssemblyName = packageAssembly.GetName().Name;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly != packageAssembly && !ReferencesAssembly(assembly, packageAssemblyName))
                {
                    continue;
                }

                foreach (Type type in GetLoadableTypes(assembly))
                {
                    if (IsConcrete(type) && baseType.IsAssignableFrom(type))
                    {
                        yield return type;
                    }
                }
            }
        }

        public static bool IsConcrete(Type type)
        {
            return type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters;
        }

        public static bool HasOnlyParameterlessConstructor(Type type)
        {
            ConstructorInfo[] constructors = type.GetConstructors(InstanceConstructorFlags);
            return constructors.Length == 1 && constructors[0].IsPublic && constructors[0].GetParameters().Length == 0;
        }

        public static string GetMissingConstructorMessage(Type type)
        {
            return $"Console type {type.FullName} must have a public parameterless constructor and no other constructors; receive dependencies through injection into the created instance instead.";
        }

        public static bool TryCreate<T>(Type type, out T instance) where T : class
        {
            instance = null;
            if (!HasOnlyParameterlessConstructor(type))
            {
                Debug.LogError(GetMissingConstructorMessage(type));
                return false;
            }

            try
            {
                instance = (T)Activator.CreateInstance(type);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Console could not create {type.FullName}: {(exception.InnerException ?? exception).Message}");
                return false;
            }
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                Debug.LogWarning($"Console skipped types of {assembly.GetName().Name} that failed to load: {exception.Message}");
                return Array.FindAll(exception.Types, type => type != null);
            }
        }

        private static bool ReferencesAssembly(Assembly assembly, string assemblyName)
        {
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name == assemblyName)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
