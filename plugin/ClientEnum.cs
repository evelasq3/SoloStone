using System;

// The compiler bakes a client enum member into the plugin as a number, and another client line can give that number to a
// different member. Looked up by name, a member takes the running client's own number.
internal static class ClientEnum
{
    // Pass nameof(Member): it compiles to text. A name this client lacks throws rather than touching another member.
    internal static T Named<T>(string name) where T : struct, Enum =>
        Enum.TryParse(name, out T value) ? value : throw new MissingFieldException(typeof(T).FullName, name);
}
