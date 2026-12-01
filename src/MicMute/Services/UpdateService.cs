using System;
using System.Reflection;
namespace MicMute.Services;
public static class UpdateService
{
    public static string? ReleaseUrl {
        get {
            foreach(var attr in Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>())
                if(attr.Key=="RepositoryUrl" && Uri.TryCreate(attr.Value,UriKind.Absolute,out var uri) && uri.Host=="github.com") return attr.Value!.TrimEnd('/')+"/releases/latest";
            return null;
        }
    }
}
