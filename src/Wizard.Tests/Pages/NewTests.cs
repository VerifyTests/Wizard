/// <summary>The new-project flow against bunit's fake NavigationManager: url in, url out (plan 8.1).</summary>
public class NewTests : WebTestContext
{
    NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    IRenderedComponent<New> Open(string url)
    {
        Navigation.NavigateTo(url);
        return Render<New>();
    }

    string CurrentUrl => Navigation.ToBaseRelativePath(Navigation.Uri);

    [Test]
    public async Task StartsAtTheFirstStep()
    {
        var page = Open("new");
        await Assert.That(page.Find("section.step-body").GetAttribute("data-step")).IsEqualTo("os");
        await Assert.That(CurrentUrl).IsEqualTo("new?step=os");
    }

    [Test]
    public async Task RestoresStateFromTheUrl()
    {
        var page = Open("new?step=ci&os=MacOS&ide=Rider&cli=Gui&tf=NUnit");
        await Assert.That(page.Find("section.step-body").GetAttribute("data-step")).IsEqualTo("ci");
        await Assert.That(page.Find("li.done button[data-step=tf] .step-value").TextContent).IsEqualTo("NUnit");
    }

    [Test]
    public async Task UrlPastAnIncompleteStepIsCorrected()
    {
        Open("new?step=output&os=Windows");
        await Assert.That(CurrentUrl).IsEqualTo("new?step=ide&os=Windows");
    }

    [Test]
    public async Task ChoosingAnOsTogglesIt()
    {
        var page = Open("new");
        await page.Find("#os-Linux").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=os&os=Linux");

        await page.Find("#os-Windows").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=os&os=Windows,Linux");
        await Assert.That(page.Find("#os-Windows").ClassList.Contains("selected")).IsTrue();
        await Assert.That(page.Find("#os-Linux").ClassList.Contains("selected")).IsTrue();

        await page.Find("#os-Linux").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=os&os=Windows");
    }

    [Test]
    public async Task ChoosingTheFirstIdeMovesOn()
    {
        var page = Open("new?step=ide&os=Windows");
        await page.Find("#ide-Rider").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=cli&os=Windows&ide=Rider");
    }

    [Test]
    public async Task ChangingTheIdeStaysOnTheStep()
    {
        var page = Open("new?step=ide&os=Windows&ide=Rider");
        await page.Find("#ide-VisualStudio").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=ide&os=Windows&ide=VisualStudio");
    }

    [Test]
    public async Task ChoosingTheFirstCliMovesOn()
    {
        var page = Open("new?step=cli&os=Windows&ide=Rider");
        await page.Find("#cli-Gui").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=tf&os=Windows&ide=Rider&cli=Gui");
    }

    [Test]
    public async Task ChangingTheCliStaysOnTheStep()
    {
        var page = Open("new?step=cli&os=Windows&ide=Rider&cli=Cli");
        await page.Find("#cli-Gui").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=cli&os=Windows&ide=Rider&cli=Gui");
    }

    [Test]
    public async Task ChoosingTheFirstTestFrameworkMovesOn()
    {
        var page = Open("new?step=tf&os=Windows&ide=Rider&cli=Cli");
        await page.Find("#tf-NUnit").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=ci&os=Windows&ide=Rider&cli=Cli&tf=NUnit");
    }

    [Test]
    public async Task ChangingTheTestFrameworkStaysOnTheStep()
    {
        var page = Open("new?step=tf&os=Windows&ide=Rider&cli=Cli&tf=XunitV3");
        await page.Find("#tf-NUnit").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=tf&os=Windows&ide=Rider&cli=Cli&tf=NUnit");
    }

    [Test]
    public async Task ChoosingTheFirstBuildServerMovesOn()
    {
        var page = Open("new?step=ci&os=Windows&ide=Rider&cli=Cli&tf=NUnit");
        await page.Find("#ci-None").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=tech&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None");
    }

    [Test]
    public async Task ChangingTheBuildServerStaysOnTheStep()
    {
        var page = Open("new?step=ci&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=GitHubActions");
        await page.Find("#ci-None").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=ci&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None");
    }

    [Test]
    public async Task NextIsGatedByTheCurrentStep()
    {
        var page = Open("new");
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();

        // Several operating systems can be chosen, so that step needs Next.
        await page.Find("#os-Windows").ClickAsync(new());
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsFalse();
        await page.Find("button.primary").ClickAsync(new());
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();

        await page.Find("#ide-Rider").ClickAsync(new());
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();

        await page.Find("#cli-Cli").ClickAsync(new());
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();

        await page.Find("#tf-NUnit").ClickAsync(new());
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();

        // The tech stack is optional, so its Next is enabled from the start.
        await page.Find("#ci-None").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=tech&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None");
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsFalse();
    }

    [Test]
    public async Task SkipOnTechClearsItAndWhatItSuggested()
    {
        var page = Open("new?step=tech&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None");
        await page.Find("[data-tech=efcore]").ClickAsync(new());
        await Assert.That(CurrentUrl).Contains("tech=efcore");

        await page.Find("button.skip").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None");
    }

    [Test]
    public async Task SkipOnPluginsClearsTheSelection()
    {
        var page = Open("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None&ext=SqlServer");
        await page.Find("button.skip").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=options&os=Windows&ide=Rider&cli=Cli&tf=NUnit&ci=None");
    }

    [Test]
    public async Task OnlyOptionalStepsHaveSkip()
    {
        var page = Open("new?step=os");
        await Assert.That(page.FindAll("button.skip")).IsEmpty();
    }

    [Test]
    public async Task ChangingOsDropsAnIdeItDoesNotOffer()
    {
        var page = Open("new?step=os&os=Windows&ide=VisualStudio");
        await page.Find("#os-Linux").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=os&os=Windows,Linux&ide=VisualStudio");

        await page.Find("#os-Windows").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=os&os=Linux");
    }

    [Test]
    public async Task SponsorExemptFillsTheMaximumTerm()
    {
        var page = Open("new?step=sponsor&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None");
        await page.Find("#sponsor-Exempt").ClickAsync(new());
        await Assert.That(CurrentUrl).EndsWith("&sponsor=Exempt&exempt=OpenSource&until=2027-09");

        await page.Find("#exempt-MaintainerConsulting").ClickAsync(new());
        await Assert.That(CurrentUrl).EndsWith("&sponsor=Exempt&exempt=MaintainerConsulting&until=2027-03");
    }

    [Test]
    public async Task SponsorWithoutAccountBlocksNext()
    {
        var page = Open("new?step=sponsor&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&sponsor=Sponsor");
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();
        await Assert.That(page.Find(".validation-error").TextContent).Contains("GitHub account");

        await page.Find("#sponsorAccount")
            .InputAsync(
            new()
            {
                Value = "acme"
            });
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsFalse();
        await Assert.That(CurrentUrl).EndsWith("&sponsor=Sponsor&account=acme");
    }

    /// <summary>Toggling a card writes the selection into the url, in registry order (plan 8.1).</summary>
    [Test]
    public async Task SelectingAPluginUpdatesTheUrl()
    {
        var page = Open("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None");
        await page.Find(".plugin-card[data-id=AngleSharp] input")
            .ChangeAsync(
            new()
            {
                Value = true
            });
        await Assert.That(CurrentUrl).Contains("&ext=AngleSharp");

        // Nothing selected is the default, so the url drops the key rather than saying so.
        await page.Find(".plugin-card[data-id=AngleSharp] input")
            .ChangeAsync(
            new()
            {Value = false});
        await Assert.That(CurrentUrl).DoesNotContain("ext=");
    }

    /// <summary>A Windows-only plugin is greyed out on another OS, says why, and is dropped from the url.</summary>
    [Test]
    public async Task WindowsOnlyPluginsAreUnavailableOffWindows()
    {
        var page = Open("new?step=plugins&os=Linux&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Http,WinForms");
        await Assert.That(CurrentUrl).DoesNotContain("WinForms");

        var card = page.Find(".plugin-card[data-id=WinForms]");
        await Assert.That(card.ClassList.Contains("unavailable")).IsTrue();
        await Assert.That(card.GetAttribute("title")).IsEqualTo("Only runs on Windows, and the operating system chosen is Linux.");
        await Assert.That(page.Find(".plugin-card[data-id=WinForms] input").HasAttribute("disabled")).IsTrue();
    }

    /// <summary>A plugin the chosen test framework cannot run is greyed out too, with the reason.</summary>
    [Test]
    public async Task PluginsTheFrameworkCannotRunAreUnavailable()
    {
        var page = Open("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=TUnit&ci=None&ext=Http,Avalonia");
        await Assert.That(CurrentUrl).DoesNotContain("Avalonia");

        var card = page.Find(".plugin-card[data-id=Avalonia]");
        await Assert.That(card.ClassList.Contains("unavailable")).IsTrue();
        await Assert.That(card.GetAttribute("title")).StartsWith("Not available for TUnit: Avalonia.Headless ships test attributes");
    }

    /// <summary>Two plugins registering the same thing cannot both be generated (plan 11.1).</summary>
    [Test]
    public async Task ConflictingPluginsBlockNext()
    {
        var page = Open("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Diagnostics,OpenTelemetry");
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsTrue();
        await Assert.That(page.Find(".interaction-notice[data-rule=activity-listener]").TextContent).Contains("ActivityListener");

        await page.Find(".plugin-card[data-id=OpenTelemetry] input")
            .ChangeAsync(
                new()
                {
                    Value = false
                });
        await Assert.That(page.Find("button.primary").HasAttribute("disabled")).IsFalse();
    }

    /// <summary>
    /// The notice is at the end of a long list, so the conflict also shows where it was caused: on
    /// both cards, and as a count beside the filter that jumps to the notices.
    /// </summary>
    [Test]
    public async Task AConflictIsMarkedOnTheCardsInvolved()
    {
        var page = Open("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Diagnostics,OpenTelemetry");
        await Assert.That(page.Find(".plugin-card.conflict[data-id=Diagnostics] .badge.conflict").TextContent).IsEqualTo("Conflicts with OpenTelemetry");
        await Assert.That(page.Find(".plugin-card.conflict[data-id=OpenTelemetry] .badge.conflict").TextContent).IsEqualTo("Conflicts with Diagnostics");
        await Assert.That(page.FindAll(".plugin-card.conflict").Count).IsEqualTo(2);
        await Assert.That(page.Find(".conflict-count").TextContent).IsEqualTo("1 conflict");

        await page.Find(".conflict-count").ClickAsync(new());
        var scrolled = JSInterop.Invocations.Single(_ => _.Identifier == "verifyWizard.scrollIntoView");
        await Assert.That(page.Find($"#{scrolled.Arguments[0]}").ClassList.Contains("interactions")).IsTrue();

        await page.Find(".plugin-card[data-id=OpenTelemetry] input")
            .ChangeAsync(
                new()
                {
                    Value = false
                });
        await Assert.That(page.FindAll(".plugin-card.conflict")).IsEmpty();
        await Assert.That(page.FindAll(".conflict-count")).IsEmpty();
    }

    /// <summary>What is not a conflict stays a notice only: the count and the red cards mean Next is held back.</summary>
    [Test]
    public async Task OtherInteractionsDoNotMarkCards()
    {
        var page = Open("new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=EntityFramework,SqlServer");
        await Assert.That(page.FindAll(".interaction-notice[data-rule=ef-sql-recording]").Count).IsEqualTo(1);
        await Assert.That(page.FindAll(".plugin-card.conflict")).IsEmpty();
        await Assert.That(page.FindAll(".conflict-count")).IsEmpty();
    }

    /// <summary>With nothing selected the options step still asks about inline snapshots, and nothing else.</summary>
    [Test]
    public async Task OptionsStepAsksOnlyInlineWhenNothingIsSelected()
    {
        var page = Open("new?step=options&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=none");
        await Assert.That(page.Find("section.step-body").GetAttribute("data-step")).IsEqualTo("options");
        await Assert.That(page.FindAll("fieldset[data-choice=inline]").Count).IsEqualTo(1);
        await Assert.That(page.FindAll(".depth-row").Count).IsEqualTo(0);
    }

    /// <summary>With nothing else on the step, choosing the storage moves on.</summary>
    [Test]
    public async Task StorageAloneMovesOn()
    {
        var page = Open("new?step=options&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None");
        await page.Find("#storage-inline").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=sponsor&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&inline=true");
    }

    /// <summary>With plugin samples on the step too, choosing the storage stays, so they are not skipped.</summary>
    [Test]
    public async Task StorageWithOtherOptionsStays()
    {
        var page = Open("new?step=options&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Http");
        await page.Find("#storage-inline").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=options&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Http&inline=true");
    }

    /// <summary>The output uses nuget.org's newest versions once they arrive (plan 15.3).</summary>
    [Test]
    public async Task OutputUsesTheNewestVersionsOnNuGet()
    {
        var page = Open("new?step=output&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None&ext=Http");
        await page.WaitForStateAsync(() => page.Find("[data-versions]").GetAttribute("data-versions") == "live");

        await Assert.That(page.Find(".versions").TextContent).IsEqualTo("Package versions are the newest stable releases on nuget.org.");
        await page.Find("#tab-Files").ClickAsync(new());
        await page.FindAll(".file-link").Single(_ => _.TextContent == "Directory.Packages.props").ClickAsync(new());
        await Assert.That(page.Find(".code-box-content").TextContent).Contains($"<PackageVersion Include=\"Verify.Http\" Version=\"{FakeNuGet.Newest}\" />");
    }

    /// <summary>Offline, the output stands with the baked versions, and says how old they are.</summary>
    [Test]
    public async Task OfflineKeepsTheBakedVersions()
    {
        NuGet.Offline = true;
        var page = Open("new?step=output&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");
        await page.WaitForStateAsync(() => page.Find("[data-versions]").GetAttribute("data-versions") == "baked");
        await Assert.That(page.Find(".versions").TextContent).StartsWith("nuget.org could not be reached");
    }

    [Test]
    public Task OutputMarkup()
    {
        var page = Open("new?step=output&os=Linux&ide=VsCode&cli=Gui&tf=TUnit&ci=None&sponsor=Ignore");
        return Verify(page.Find("section.step-body .output-actions").OuterHtml, "html");
    }

    /// <summary>A link can open on a tab, wherever in the query it is named.</summary>
    [Test]
    public async Task OutputOpensOnTheTabInTheUrl()
    {
        var page = Open("new?step=output&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None&tab=AI");
        await Assert.That(page.Find("[role=tab][aria-selected=true]").Id).IsEqualTo("tab-AI");
        await Assert.That(CurrentUrl).IsEqualTo("new?step=output&tab=AI&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");

        // what is generated is the same whichever tab is open, including the link back to the wizard
        var instructions = page.Find("pre.ai-markdown").TextContent;
        await Assert.That(instructions).Contains("/new?step=output&os=Windows");
        await Assert.That(instructions).DoesNotContain("tab=");
    }

    [Test]
    public async Task ChoosingATabIsWrittenToTheUrl()
    {
        var page = Open("new?step=output&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");
        await page.Find("#tab-Files").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=output&tab=Files&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");

        await page.Find("#tab-Guide").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=output&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");
    }

    [Test]
    public async Task LeavingTheOutputDropsTheTab()
    {
        var page = Open("new?step=output&tab=AI&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");
        await page.Find("button.back").ClickAsync(new());
        await Assert.That(CurrentUrl).IsEqualTo("new?step=sponsor&os=Windows&ide=Rider&cli=Gui&tf=XunitV3&ci=None");
    }

    [Test]
    public async Task RenamingTheSolutionRenamesTheFiles()
    {
        var page = Open("new?step=output&os=Linux&ide=Other&cli=Gui&tf=XunitV3&ci=None");
        await page.Find("#solutionName").ChangeAsync(
            new()
            {
                Value = "Acme Tools!"
            });
        await Assert.That(CurrentUrl).Contains("&name=AcmeTools");

        await page.Find("#tab-Files").ClickAsync(new());
        var files = page.FindAll(".file-link").Select(_ => _.TextContent).ToList();
        await Assert.That(page.Find(".file-root").TextContent).IsEqualTo("AcmeTools/");
        await Assert.That(files).Contains("src/AcmeTools.Tests/AcmeTools.Tests.csproj");
    }
}
