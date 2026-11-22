using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DanWRTools.DevConsole
{
    internal sealed class ConsoleParsers
    {
        public ConsoleParsers()
        {
            Assembly packageAssembly = typeof(ConsoleParsers).Assembly;

            foreach (Type parserType in ConsoleTypeScanner.FindConcreteTypes(typeof(ConsoleParameterParser)))
            {
                if (!ConsoleTypeScanner.TryCreate(parserType, out ConsoleParameterParser parser))
                {
                    continue;
                }

                if (_parsers.TryGetValue(parser.ParameterType, out ConsoleParameterParser registeredParser))
                {
                    bool isRegisteredDefault = registeredParser.GetType().Assembly == packageAssembly;
                    bool isNewDefault = parserType.Assembly == packageAssembly;
                    if (isRegisteredDefault == isNewDefault)
                    {
                        Debug.LogError($"Console parser {parserType.Name} is ignored: {registeredParser.GetType().Name} already parses {parser.ParameterType.Name}.");
                        continue;
                    }

                    if (isNewDefault)
                    {
                        continue;
                    }
                }

                _parsers[parser.ParameterType] = parser;
            }
        }

        private readonly Dictionary<Type, ConsoleParameterParser> _parsers = new();

        public bool TryGet(Type parameterType, out ConsoleParameterParser parser)
        {
            if (_parsers.TryGetValue(parameterType, out parser))
            {
                return true;
            }

            if (!parameterType.IsEnum)
            {
                return false;
            }

            parser = (ConsoleParameterParser)Activator.CreateInstance(typeof(EnumParser<>).MakeGenericType(parameterType));
            _parsers.Add(parameterType, parser);
            return true;
        }

        public ConsoleParameterParser<T> Get<T>()
        {
            if (!TryGet(typeof(T), out ConsoleParameterParser parser))
            {
                throw new InvalidOperationException($"No console parser for {typeof(T).Name}.");
            }

            return (ConsoleParameterParser<T>)parser;
        }
    }
}
