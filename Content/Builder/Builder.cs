using MonoGame.Framework.Content.Pipeline.Builder;


// If you need to debug the content build process you can enable
// this, build your game, then attach the debugger when prompted.
//System.Diagnostics.Debugger.Launch();


var builder = new Builder();

// We depend on the build arguments from the command line which
// are typically passed from your game project build commands.
if (args.Length > 0)
{
    builder.Run(args);
}
else
{
    // NOTE: You could create your own ContentBuilderParams
    // and configure it and pass it to Run if you don't want
    // to depend on the caller passing the right arguments.

    // Calling this will just return the help message.
    builder.Run(new ContentBuilderParams { Mode = ContentBuilderMode.None });
}

return builder.FailedToBuild > 0 ? -1 : 0;


public class Builder : ContentBuilder
{
    /// <summary>
    /// Includes the files matched by the wildcard rule in the content build.
    /// </summary>
    /// <returns>A content collection containing the wildcard inclusion rule.</returns>
    public override IContentCollection GetContentCollection()
    {
        var content = new ContentCollection();

        content.Include<WildcardRule>("*");

        return content;
    }
}
