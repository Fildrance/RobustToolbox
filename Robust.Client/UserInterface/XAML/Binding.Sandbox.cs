using System.Reflection;
using Robust.Shared;
using Robust.Shared.ContentPack;
using Robust.Shared.IoC;

#pragma warning disable IDE0130
namespace Avalonia.Data;
#pragma warning restore IDE0130

public sealed partial class Binding
{
    private static IModLoaderInternal GetModLoader()
    {
        return IoCManager.Resolve<IModLoaderInternal>();
    }

    private static void EnsureMemberAccessAllowed(
        IModLoaderInternal modLoader,
        MemberInfo member,
        string accessDescription)
    {
        if (modLoader.IsContentMemberAccessAllowed(member))
            return;

        throw new SandboxArgumentException(
            $"Sandbox denied {accessDescription} "
            + $"{member.DeclaringType?.FullName ?? member.Module.Name}.{member.Name}."
        );
    }
}
