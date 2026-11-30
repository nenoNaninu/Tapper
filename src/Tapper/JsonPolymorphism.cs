using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Tapper;

internal static class JsonPolymorphism
{
    public const string DefaultDiscriminatorPropertyName = "$type";

    public static IReadOnlyList<JsonDerivedTypeInfo> GetDerivedTypes(INamedTypeSymbol baseType, ITranspilationOptions options)
    {
        if (options.SerializerOption != SerializerOption.Json || !options.EnableAttributeReference || !baseType.IsAbstract)
        {
            return Array.Empty<JsonDerivedTypeInfo>();
        }

        var result = new List<JsonDerivedTypeInfo>();

        foreach (var attr in baseType.GetAttributes())
        {
            if (!options.SpecialSymbols.JsonDerivedTypeAttributes.Any(x => SymbolEqualityComparer.Default.Equals(attr.AttributeClass, x)))
            {
                continue;
            }

            if (attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is not INamedTypeSymbol derivedType)
            {
                continue;
            }

            // All derived types must be transpiled, otherwise the regular output is used.
            if (!options.SourceTypes.Contains(derivedType.OriginalDefinition, SymbolEqualityComparer.Default))
            {
                return Array.Empty<JsonDerivedTypeInfo>();
            }

            var discriminator = attr.ConstructorArguments.Length > 1 ? attr.ConstructorArguments[1].Value : null;
            result.Add(new JsonDerivedTypeInfo(baseType, derivedType, discriminator));
        }

        return result;
    }

    public static bool IsPolymorphicBase(INamedTypeSymbol typeSymbol, ITranspilationOptions options) => GetDerivedTypes(typeSymbol, options).Count > 0;

    public static string GetDiscriminatorPropertyName(INamedTypeSymbol baseType, ITranspilationOptions options)
    {
        foreach (var attr in baseType.GetAttributes())
        {
            if (!options.SpecialSymbols.JsonPolymorphicAttributes.Any(x => SymbolEqualityComparer.Default.Equals(attr.AttributeClass, x)))
            {
                continue;
            }

            foreach (var namedArg in attr.NamedArguments)
            {
                if (namedArg.Key == "TypeDiscriminatorPropertyName" && namedArg.Value.Value is string name)
                {
                    return name;
                }
            }
        }

        return DefaultDiscriminatorPropertyName;
    }

    public static JsonDerivedTypeInfo? FindDerivedTypeInfo(INamedTypeSymbol derivedType, ITranspilationOptions options)
    {
        for (var current = derivedType.BaseType; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var info in GetDerivedTypes(current, options))
            {
                if (SymbolEqualityComparer.Default.Equals(info.Type.OriginalDefinition, derivedType.OriginalDefinition))
                {
                    return info;
                }
            }
        }

        return null;
    }

    public static JsonDiscriminator? GetDiscriminator(INamedTypeSymbol derivedType, ITranspilationOptions options)
    {
        var info = FindDerivedTypeInfo(derivedType, options);

        if (info?.Discriminator is null)
        {
            return null;
        }

        return new JsonDiscriminator(info.BaseType, GetDiscriminatorPropertyName(info.BaseType, options), info.Discriminator);
    }

    public static IEnumerable<ISymbol> GetMembers(INamedTypeSymbol typeSymbol, ITranspilationOptions options)
    {
        var info = FindDerivedTypeInfo(typeSymbol, options);

        if (info is null)
        {
            return typeSymbol.GetPublicFieldsAndProperties().IgnoreStatic();
        }

        // The polymorphic base is a union and cannot be intersected, so the members of the base chain are inlined.
        return GetInlinedBaseTypes(typeSymbol, info.BaseType)
            .Reverse()
            .Append(typeSymbol)
            .SelectMany(static x => x.GetPublicFieldsAndProperties().IgnoreStatic());
    }

    public static INamedTypeSymbol? GetIntersectedBaseType(INamedTypeSymbol typeSymbol, ITranspilationOptions options)
    {
        var info = FindDerivedTypeInfo(typeSymbol, options);
        var baseType = info is not null ? info.BaseType.BaseType : typeSymbol.BaseType;

        if (baseType is null
            || baseType.SpecialType == SpecialType.System_Object
            || !options.SourceTypes.Contains(baseType.ConstructedFrom, SymbolEqualityComparer.Default)
            || IsPolymorphicBase(baseType, options))
        {
            return null;
        }

        return baseType;
    }

    private static IEnumerable<INamedTypeSymbol> GetInlinedBaseTypes(INamedTypeSymbol derivedType, INamedTypeSymbol polymorphicBase)
    {
        for (var current = derivedType.BaseType; current is not null; current = current.BaseType)
        {
            yield return current;

            if (SymbolEqualityComparer.Default.Equals(current, polymorphicBase))
            {
                yield break;
            }
        }
    }
}

internal record JsonDerivedTypeInfo(INamedTypeSymbol BaseType, INamedTypeSymbol Type, object? Discriminator);

internal record JsonDiscriminator(INamedTypeSymbol BaseType, string PropertyName, object Value);
