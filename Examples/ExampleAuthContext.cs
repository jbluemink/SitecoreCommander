namespace SitecoreCommander.Examples
{
    public enum ExampleAuthMode
    {
        Auto,
        Jwt,
        UserJson,
        Interactive
    }

    internal static class ExampleAuthContext
    {
        internal static ExampleAuthMode SelectedMode { get; set; } = ExampleAuthMode.Auto;
    }
}
