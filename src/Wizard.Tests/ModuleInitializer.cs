static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Init()
    {
        VerifierSettings.AddExtraSettings(_ => _.OmitTrailingIndentSpace = true);
        VerifyPlaywright.Initialize();
        VerifierSettings.InitializePlugins();

        // Blazor emits <!--!--> markers around every rendered region, which outnumber the real markup and
        // carry no information. Verify runs this kind of scrubber before the pretty print, which would
        // otherwise read the one in the title as text, since a title cannot hold a comment.
        VerifierSettings.ScrubReplace("html", "<!--!-->", "");

        // Playwright hands back the page markup as one long line, which makes a snapshot diff
        // unreadable and hides where a change actually landed. AngleSharp re-serializes it as an
        // indented tree, so a diff points at the element that moved.
        HtmlPrettyPrint.All(nodes =>
        {
            ScrubCaretHiding(nodes);
        });

        // The wizard bundles its own fonts (see wwwroot/fonts/readme.md), so layout — and therefore
        // screenshot dimensions — match on every OS. What still differs is rasterization: FreeType
        // and DirectWrite hint and antialias the same outlines differently. SSIM compares structure
        // rather than exact pixels, so a lenient threshold absorbs that while still catching real
        // layout changes.
        VerifierSettings.UseSsimForPng(.7);

        VerifierSettings.ScrubLinesWithReplace(_ =>
            Regex.Replace(
                _,
                "blazor:elementreference=\"[^\"]*\"",
                "blazor:elementreference=\"scrubbed\"",
                RegexOptions.IgnoreCase));
    }

    static Regex caretHiding = new(@"\s*caret-color\s*:\s*transparent\s*!\s*important\s*;?", RegexOptions.IgnoreCase);

    /// <summary>
    /// Before every screenshot Playwright stamps <c>caret-color: transparent !important</c> as an inline
    /// style on each <c>input</c>/<c>textarea</c>/<c>[contenteditable]</c>, then restores the property
    /// afterwards, which can leave an empty <c>style</c> attribute behind depending on machine speed.
    /// Neither form belongs in the snapshot: normalize both away.
    /// </summary>
    static void ScrubCaretHiding(INodeList nodes)
    {
        foreach (var element in nodes.DescendantsAndSelf<IElement>())
        {
            var style = element.GetAttribute("style");
            if (style == null)
            {
                continue;
            }

            var scrubbed = caretHiding.Replace(style, "");
            if (scrubbed.Trim().Length == 0)
            {
                element.RemoveAttribute("style");
                continue;
            }

            if (scrubbed != style)
            {
                element.SetAttribute("style", scrubbed);
            }
        }
    }
}
