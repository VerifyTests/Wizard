/// <summary>Journeys through the published app in Chromium (plan 17.3).</summary>
[ParallelLimiter<BrowserParallelLimit>]
public class EndToEndTests
{
    static PublishedWizard wizard => PublishedWizard.Shared;

    [Test]
    public async Task NewFlowToZipDownload()
    {
        var page = await ScreenSnapshotTests.Open("/", ".entry-cards");
        await page.ClickAsync("a.entry-card[href=new]");
        // The operating systems need Next, since several can be chosen; the first choice on each other step moves on by itself.
        await page.ClickAsync("#os-Linux");
        await page.ClickAsync("button.primary");
        await page.ClickAsync("#ide-Rider");
        await page.ClickAsync("#cli-Gui");
        await page.ClickAsync("#tf-NUnit");
        await page.ClickAsync("#ci-AzureDevOps");

        // The tech stack and the plugins are optional, and the options step starts on the defaults,
        // so all three are passed by moving on.
        await page.WaitForSelectorAsync(".tech-group");
        await page.ClickAsync("button.primary");
        await page.WaitForSelectorAsync(".plugin-card[data-id=AngleSharp]");
        await page.ClickAsync("button.primary");
        await page.WaitForSelectorAsync(".choice[data-choice=inline]");
        await page.ClickAsync("button.primary");

        await page.ClickAsync("#sponsor-Exempt");
        await page.ClickAsync("button.primary");

        await page.WaitForSelectorAsync("button.download-zip");
        await Assert.That(page.Url).EndsWith("/new?step=output&os=Linux&ide=Rider&cli=Gui&tf=NUnit&ci=AzureDevOps&sponsor=Exempt&exempt=OpenSource&until=2027-09");

        var download = await page.RunAndWaitForDownloadAsync(() => page.ClickAsync("button.download-zip"));
        await Assert.That(download.SuggestedFilename).IsEqualTo("VerifySample.zip");
        var path = Path.Combine(Path.GetTempPath(), $"wizard-{Guid.NewGuid():N}.zip");
        await download.SaveAsAsync(path);
        try
        {
            await using var archive = await ZipFile.OpenReadAsync(path);
            var entries = archive.Entries.Select(_ => _.FullName).ToList();
            await Assert.That(entries).Contains("VerifySample/src/VerifySample.Tests/ModuleInitializer.cs");
            await Assert.That(entries).Contains("VerifySample/azure-pipelines.yml");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task SharedLinkOpensTheSameState()
    {
        const string url = "/new?step=output&os=MacOS&ide=Rider&cli=Cli&tf=Expecto&ci=None&name=Acme&sponsor=Private&until=2027-06";
        var first = await ScreenSnapshotTests.Open(url, "button.download-zip");
        var second = await ScreenSnapshotTests.Open(new Uri(first.Url).PathAndQuery, "button.download-zip");

        await Assert.That(second.Url).IsEqualTo(first.Url);
        await Assert.That(await second.InputValueAsync("#solutionName")).IsEqualTo("Acme");
        var values = await second.Locator(".breadcrumb .step-value").AllTextContentsAsync();
        await Assert.That(string.Join(" | ", values)).IsEqualTo("MacOS | JetBrains Rider | Prefer CLI | Expecto | No build server | None | None | Defaults | Private arrangement");
    }

    /// <summary>A link can open on a tab of the output, and choosing another one changes the link.</summary>
    [Test]
    public async Task SharedLinkOpensOnATab()
    {
        const string answers = "os=MacOS&ide=Rider&cli=Cli&tf=NUnit&ci=None&sponsor=Ignore";
        var page = await ScreenSnapshotTests.Open($"/new?step=output&{answers}&tab=AI", "pre.ai-markdown");
        await Assert.That(await page.GetAttributeAsync("#tab-AI", "aria-selected")).IsEqualTo("true");

        // the tabs are part way down the page, and writing the url must not scroll back to the top
        await page.EvaluateAsync("() => scrollTo(0, 200)");
        await page.ClickAsync("#tab-Files");
        await page.WaitForSelectorAsync(".file-browser");
        await Assert.That(page.Url).EndsWith($"/new?step=output&tab=Files&{answers}");
        await Assert.That(await page.EvaluateAsync<int>("() => Math.round(scrollY)")).IsEqualTo(200);
    }

    /// <summary>
    /// Selecting two plugins that register the same thing blocks the step, and the notice says which
    /// ones (plan 11.1). Deselecting one unblocks it.
    /// </summary>
    [Test]
    public async Task ConflictingPluginsBlockTheStep()
    {
        var page = await ScreenSnapshotTests.Open(
            "/new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Diagnostics,OpenTelemetry",
            ".interaction-notice[data-rule=activity-listener]");

        var next = page.Locator("button.primary");
        await Assert.That(await next.IsDisabledAsync()).IsTrue();

        await page.ClickAsync(".plugin-card[data-id=OpenTelemetry] input");
        await page.WaitForSelectorAsync(".interaction-notice[data-rule=activity-listener]", state: WaitForSelectorState.Detached);
        await Assert.That(await next.IsDisabledAsync()).IsFalse();
    }

    /// <summary>
    /// The notices are below a long list of cards. The count beside the filter is there for a conflict
    /// whose notice is out of sight, and brings it into view without leaving the step.
    /// </summary>
    [Test]
    public async Task TheConflictCountJumpsToTheNotices()
    {
        var page = await ScreenSnapshotTests.Open(
            "/new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=Diagnostics,OpenTelemetry",
            ".conflict-count");

        var notice = page.Locator(".interaction-notice[data-rule=activity-listener]");
        await Assertions.Expect(notice).Not.ToBeInViewportAsync();

        await page.ClickAsync(".conflict-count");
        await Assertions.Expect(notice).ToBeInViewportAsync();
        await Assert.That(page.Url).Contains("/new?step=plugins&");
    }

    /// <summary>The options step writes the depth and the choice into the url, so the link carries them.</summary>
    [Test]
    public async Task OptionsAreCarriedInTheUrl()
    {
        var page = await ScreenSnapshotTests.Open(
            "/new?step=options&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=None&ext=EntityFramework",
            ".depth-row[data-id=EntityFramework]");

        await page.ClickAsync(".depth-row[data-id=EntityFramework] .depth-option:text-is('Minimal')");
        await page.ClickAsync(".choice[data-choice=ef-sql-format] label:has-text('Write it verbatim') input");

        // The wizard replaces the history entry rather than navigating, so there is no load to wait for.
        await page.WaitForFunctionAsync(
            "() => location.search.includes('min=EntityFramework') && location.search.includes('opt=ef-sql-format:false')");
    }

    /// <summary>The "already using" step reads a chosen Directory.Packages.props in the browser and ticks what it references.</summary>
    [Test]
    public async Task APackagesPropsFillsInAlreadyUsing()
    {
        var page = await ScreenSnapshotTests.Open("/add?step=have&tf=NUnit", "#packagesProps");
        await page.SetInputFilesAsync(
            "#packagesProps",
            new FilePayload
            {
                Name = PackagesProps.FileName,
                MimeType = "text/xml",
                Buffer =
                [
                    .. """
                       <Project>
                         <ItemGroup>
                           <PackageVersion Include="Verify.NUnit" Version="1.0.0" />
                           <PackageVersion Include="Verify.SqlServer" Version="1.0.0" />
                           <PackageVersion Include="Verify.Http" Version="1.0.0" />
                         </ItemGroup>
                       </Project>
                       """u8
                ]
            });

        await page.WaitForSelectorAsync(".packages-result");
        await Assert.That(await page.TextContentAsync(".packages-result"))
            .IsEqualTo("Directory.Packages.props: found Verify.Http, Verify.SqlServer.");
        await Assert.That(await page.IsCheckedAsync(".existing-item[data-id=SqlServer] input")).IsTrue();
        await Assert.That(page.Url).EndsWith("/add?step=have&tf=NUnit&have=Http,SqlServer");
    }

    /// <summary>
    /// Plan 17.3: a plugin readme's deep link, in a browser that remembers the project already has
    /// Verify.SqlServer. The recording interaction appears though only EF Core is being added, and the
    /// download is the changes to merge, with SqlServer's call rewritten.
    /// </summary>
    [Test]
    public async Task AddFlowFromADeepLinkWithRememberedPlugins()
    {
        var page = await wizard.NewIsolatedPage();
        try
        {
            await page.GotoAsync(wizard.Url());
            await page.WaitForSelectorAsync(".entry-cards");
            await page.EvaluateAsync($"localStorage.setItem('{BrowserMemory.ExistingKey}', 'SqlServer')");

            await page.GotoAsync(wizard.Url("/add/EntityFramework"));
            await page.ClickAsync("#tf-NUnit");

            // the "already using" step, restored from the browser
            await page.WaitForSelectorAsync(".restored");
            await Assert.That(await page.IsCheckedAsync(".existing-item[data-id=SqlServer] input")).IsTrue();
            await page.ClickAsync("button.primary");

            await page.WaitForSelectorAsync(".interaction-notice[data-rule=ef-sql-recording]");
            await Assert.That(page.Url).EndsWith("/add?step=plugins&tf=NUnit&have=SqlServer&ext=EntityFramework");

            await page.GotoAsync(wizard.Url("/add?step=output&tf=NUnit&have=SqlServer&ext=EntityFramework"));
            var download = await page.RunAndWaitForDownloadAsync(() => page.ClickAsync("button.download-zip"));
            await Assert.That(download.SuggestedFilename).IsEqualTo("verify-additions.zip");
            var path = Path.Combine(Path.GetTempPath(), $"wizard-{Guid.NewGuid():N}.zip");
            await download.SaveAsAsync(path);
            try
            {
                await using var archive = await ZipFile.OpenReadAsync(path);
                var initializer = archive.GetEntry("verify-additions/ModuleInitializer.cs");
                await Assert.That(initializer).IsNotNull();
                using var reader = new StreamReader(await initializer!.OpenAsync());
                await Assert.That(await reader.ReadToEndAsync()).Contains("VerifySqlServer.Initialize(recordCommands: false);");
                await Assert.That(archive.GetEntry($"verify-additions/{AdditionGenerator.PackagesFragment}")).IsNotNull();
            }
            finally
            {
                File.Delete(path);
            }
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    /// <summary>A stack chosen on one visit is there on the next, and the step says where it came from (plan 8.2).</summary>
    [Test]
    public async Task TheTechStackIsRememberedBetweenVisits()
    {
        var page = await wizard.NewIsolatedPage();
        try
        {
            await page.GotoAsync(wizard.Url("/add/by-tech?step=tech&tf=XunitV3"));
            await page.ClickAsync(".chip[data-tech=serilog]");
            await page.WaitForFunctionAsync("() => location.search.includes('tech=serilog')");

            var next = await page.Context.NewPageAsync();
            await next.GotoAsync(wizard.Url("/add/by-tech?step=tech&tf=XunitV3"));
            await next.WaitForSelectorAsync(".restored");
            await Assert.That(await next.GetAttributeAsync(".chip[data-tech=serilog]", "aria-pressed")).IsEqualTo("true");
            // the remembered stack's recommendation came with it
            await Assert.That(next.Url).Contains("ext=Serilog");
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }

    [Test]
    public async Task BackAndForwardMoveBetweenSteps()
    {
        var page = await ScreenSnapshotTests.Open("/new", "#os-Windows");
        await page.ClickAsync("#os-Windows");
        await page.ClickAsync("button.primary");
        await page.WaitForSelectorAsync("#ide-Rider");

        await page.GoBackAsync();
        await page.WaitForSelectorAsync("#os-Windows.selected");

        await page.GoForwardAsync();
        await page.WaitForSelectorAsync("#ide-Rider");
    }

    [Test]
    public async Task NextStartsTheNextStepAtTheTop()
    {
        var page = await ScreenSnapshotTests.Open("/new?step=plugins&os=Windows&ide=Rider&cli=Cli&tf=XunitV3&ci=GitHubActions", ".plugin-card[data-id=AngleSharp]");
        await page.EvaluateAsync("() => window.scrollTo(0, document.body.scrollHeight)");
        await Assert.That(await page.EvaluateAsync<double>("() => window.scrollY")).IsGreaterThan(0);

        await page.ClickAsync("button.primary");
        await page.WaitForSelectorAsync(".choice[data-choice=inline]");
        await page.WaitForFunctionAsync("() => window.scrollY === 0");
    }
}
