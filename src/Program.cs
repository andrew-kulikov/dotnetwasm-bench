using System.Runtime.InteropServices.JavaScript;

partial class Program
{
    static void Main() => ManagedEntry();

    [JSImport("globalThis.managedEntry")]
    internal static partial void ManagedEntry();
}
