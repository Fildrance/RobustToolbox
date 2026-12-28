using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;

namespace Robust.Shared.ContentPack;

internal sealed partial class AssemblyTypeChecker
{
    private readonly ConditionalWeakTable<Type, ConcurrentDictionary<RuntimeMemberKey, bool>> _runtimeMemberAccess = new();

    internal bool IsMemberAccessAllowed(MemberInfo member)
    {
        if (DisableTypeCheck)
            return true;

        member = Canonicalize(member);
        if (member.DeclaringType is not { } declaringType)
            return false;
        if (declaringType.IsArray)
            return true;

        int metadataToken;
        try
        {
            metadataToken = member.MetadataToken;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        var cache = _runtimeMemberAccess.GetValue(
            declaringType,
            static _ => new ConcurrentDictionary<RuntimeMemberKey, bool>()
        );
        return cache.GetOrAdd(
            new RuntimeMemberKey(member.MemberType, metadataToken),
            _ => IsMemberAccessAllowedCore(member)
        );
    }

    private readonly record struct RuntimeMemberKey(MemberTypes MemberType, int MetadataToken);

    private bool IsMemberAccessAllowedCore(MemberInfo member)
    {
        if (member.DeclaringType is not { } declaringType)
            return false;

#pragma warning disable RA0004
        var config = _config.Result;
#pragma warning restore RA0004

        if (!IsRuntimeTypeAccessAllowed(config, declaringType, out var typeConfig))
            return false;

        if (typeConfig.All)
            return true;

        return member switch
        {
            FieldInfo field => IsFieldAccessAllowed(typeConfig, field),
            MethodInfo method => IsMethodAccessAllowed(typeConfig, method),
            _ => false,
        };
    }

    private static bool IsFieldAccessAllowed(TypeConfig typeConfig, FieldInfo field)
    {
        var fieldType = ConvertRuntimeType(field.FieldType);
        if (fieldType == null)
            return false;

        foreach (var allowed in typeConfig.FieldsParsed)
        {
            if (allowed.Name == field.Name && fieldType.WhitelistEquals(allowed.FieldType))
                return true;
        }

        return false;
    }

    private static bool IsMethodAccessAllowed(TypeConfig typeConfig, MethodInfo method)
    {
        var returnType = ConvertRuntimeType(method.ReturnType);
        var parameters = method.GetParameters();
        if (returnType == null)
            return false;

        var parameterTypes = new MType[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            var converted = ConvertRuntimeType(parameters[i].ParameterType);
            if (converted == null)
                return false;

            parameterTypes[i] = converted;
        }

        foreach (var allowed in typeConfig.MethodsParsed)
        {
            if (allowed.Name != method.Name
                || allowed.GenericParameterCount != method.GetGenericArguments().Length
                || allowed.ParameterTypes.Length != parameterTypes.Length
                || !returnType.WhitelistEquals(allowed.ReturnType))
            {
                continue;
            }

            var parametersMatch = true;
            for (var i = 0; i < parameterTypes.Length; i++)
            {
                if (parameterTypes[i].WhitelistEquals(allowed.ParameterTypes[i]))
                    continue;

                parametersMatch = false;
                break;
            }

            if (parametersMatch)
                return true;
        }

        return false;
    }

    private static MemberInfo Canonicalize(MemberInfo member)
    {
        var declaringType = member.DeclaringType;
        if (declaringType == null || !declaringType.IsConstructedGenericType)
            return member;

        var definition = declaringType.GetGenericTypeDefinition();
        const BindingFlags flags = BindingFlags.DeclaredOnly
                                   | BindingFlags.Instance
                                   | BindingFlags.Static
                                   | BindingFlags.Public
                                   | BindingFlags.NonPublic;

        foreach (var candidate in definition.GetMember(member.Name, flags))
        {
            if (candidate.MemberType != member.MemberType
                || candidate.MetadataToken != member.MetadataToken
                || candidate.Module != member.Module)
            {
                continue;
            }

            return candidate;
        }

        return member;
    }

    private static bool IsRuntimeTypeAccessAllowed(
        SandboxConfig config,
        Type type,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TypeConfig? typeConfig)
    {
        if (type.IsGenericType)
            type = type.GetGenericTypeDefinition();

        if (type.DeclaringType is { } declaringType)
        {
            if (!IsRuntimeTypeAccessAllowed(config, declaringType, out var parentConfig))
            {
                typeConfig = null;
                return false;
            }

            if (parentConfig.All)
            {
                typeConfig = TypeConfig.DefaultAll;
                return true;
            }

            if (parentConfig.NestedTypes != null
                && parentConfig.NestedTypes.TryGetValue(type.Name, out typeConfig))
            {
                return true;
            }

            typeConfig = null;
            return false;
        }

        foreach (var whitelistedNamespace in config.WhitelistedNamespaces)
        {
            if (type.Namespace?.StartsWith(whitelistedNamespace) == true)
            {
                typeConfig = TypeConfig.DefaultAll;
                return true;
            }
        }

        if (type.Namespace != null
            && config.Types.TryGetValue(type.Namespace, out var namespaceTypes)
            && namespaceTypes.TryGetValue(type.Name, out typeConfig))
        {
            return true;
        }

        typeConfig = null;
        return false;
    }

    private static MType? ConvertRuntimeType(Type type)
    {
        if (type.IsByRef)
        {
            var elementType = ConvertRuntimeType(type.GetElementType()!);
            return elementType == null ? null : new MTypeByRef(elementType);
        }

        if (type.IsPointer)
        {
            var elementType = ConvertRuntimeType(type.GetElementType()!);
            return elementType == null ? null : new MTypePointer(elementType);
        }

        if (type.IsSZArray)
        {
            var elementType = ConvertRuntimeType(type.GetElementType()!);
            return elementType == null ? null : new MTypeSZArray(elementType);
        }

        if (type.IsArray)
            return null;

        if (type.IsGenericParameter)
        {
            return type.DeclaringMethod == null
                ? new MTypeGenericTypePlaceHolder(type.GenericParameterPosition)
                : new MTypeGenericMethodPlaceHolder(type.GenericParameterPosition);
        }

        var primitive = ConvertPrimitive(type);
        if (primitive != null)
            return new MTypePrimitive(primitive.Value);

        if (type.IsGenericType)
        {
            var definition = ConvertRuntimeType(type.GetGenericTypeDefinition());
            if (definition == null)
                return null;

            var arguments = type.GetGenericArguments();
            var converted = ImmutableArray.CreateBuilder<MType>(arguments.Length);
            foreach (var argument in arguments)
            {
                var convertedArgument = ConvertRuntimeType(argument);
                if (convertedArgument == null)
                    return null;

                converted.Add(convertedArgument);
            }

            return new MTypeGeneric(definition, converted.MoveToImmutable());
        }

        return CreateParsedRuntimeType(type);
    }

    private static MTypeParsed? CreateParsedRuntimeType(Type type)
    {
        if (type.DeclaringType != null)
        {
            var parent = CreateParsedRuntimeType(type.DeclaringType);
            return parent == null ? null : new MTypeParsed(type.Name, parent);
        }

        return type.FullName == null ? null : new MTypeParsed(type.FullName);
    }

    private static PrimitiveTypeCode? ConvertPrimitive(Type type)
    {
        if (type == typeof(void))
            return PrimitiveTypeCode.Void;
        if (type == typeof(bool))
            return PrimitiveTypeCode.Boolean;
        if (type == typeof(char))
            return PrimitiveTypeCode.Char;
        if (type == typeof(sbyte))
            return PrimitiveTypeCode.SByte;
        if (type == typeof(byte))
            return PrimitiveTypeCode.Byte;
        if (type == typeof(short))
            return PrimitiveTypeCode.Int16;
        if (type == typeof(ushort))
            return PrimitiveTypeCode.UInt16;
        if (type == typeof(int))
            return PrimitiveTypeCode.Int32;
        if (type == typeof(uint))
            return PrimitiveTypeCode.UInt32;
        if (type == typeof(long))
            return PrimitiveTypeCode.Int64;
        if (type == typeof(ulong))
            return PrimitiveTypeCode.UInt64;
        if (type == typeof(float))
            return PrimitiveTypeCode.Single;
        if (type == typeof(double))
            return PrimitiveTypeCode.Double;
        if (type == typeof(string))
            return PrimitiveTypeCode.String;
        if (type == typeof(nint))
            return PrimitiveTypeCode.IntPtr;
        if (type == typeof(nuint))
            return PrimitiveTypeCode.UIntPtr;
        if (type == typeof(object))
            return PrimitiveTypeCode.Object;

        return null;
    }
}
