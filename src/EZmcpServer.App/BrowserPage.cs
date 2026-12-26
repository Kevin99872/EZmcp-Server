using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EZmcpServer.Core;

namespace EZmcpServer.App;

/// <summary>Model hub: the category menu and search of huggingface.co/models, on the public API.</summary>
public partial class MainWindow
{
    /// <summary>Kept on the window so filters survive theme / language changes.</summary>
    sealed class HubState
    {
        public HfQuery Query = new();
        public string Tab = "task";
        public List<HfModel> Results = new();
        public string? Next, Error;
        public bool Loading, Searched, DroppedTask;
        public int Version, FileVersion;
        public HfModel? Selected;
        public List<HfVariant>? Variants;
        public string? FilesError;
    }

    readonly HubState _hub = new();

    static Button Chip(string text, bool on, Action click)
    {
        var b = new Button { Content = text };
        b.Classes.Add("chip"); if (on) b.Classes.Add("on");
        b.Click += (_, _) => click();
        return b;
    }

    static string Count(long n) => n >= 1_000_000 ? $"{n / 1e6:0.#}M" : n >= 1_000 ? $"{n / 1e3:0.#}k" : n.ToString();

    /// <summary>Framework drop-down shared by the build pages and the hub.</summary>
    ComboBox FrameworkBox(Action changed)
    {
        var box = new ComboBox
        {
            ItemsSource = Frameworks.All.Select(f => f.AppleOnly ? $"{f.Name}  (Apple Silicon)" : f.Name).ToList(),
            SelectedIndex = Frameworks.All.IndexOf(Frameworks.Current), MinWidth = 220,
        };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            ModelSettings.SaveFramework(Frameworks.All[box.SelectedIndex].Id);
            changed();
        };
        return box;
    }

    /// <summary>Card selector. Single choice everywhere except Strata, which takes any number of cards.</summary>
    Control GpuPicker(Action changed)
    {
        var all = _env?.Gpus ?? new();
        if (all.Count == 0) return Muted(_env == null ? L.T("log.running") : L.T("env.none"));

        if (Frameworks.Current.Id == "strata" && all.Any(g => g.Nvidia))
        {
            var chosen = Gpus.StrataSelection(all);
            var panel = new StackPanel { Spacing = 4 };
            foreach (var g in all.Where(g => g.Nvidia))
            {
                var index = g.CudaIndex!.Value;
                var box = new CheckBox { Content = $"{index}: {g.Label}", IsChecked = chosen.Contains(index) };
                box.IsCheckedChanged += (_, _) =>
                {
                    var set = Gpus.StrataSelection(all);
                    set.Remove(index); if (box.IsChecked == true) set.Add(index);
                    ModelSettings.SaveStrataGpus(set.OrderBy(i => i));
                    changed();
                };
                panel.Children.Add(box);
            }
            panel.Children.Add(Muted(L.T("gpu.strata.auto")));
            if (chosen.Count > 1 && all.Any(g => chosen.Contains(g.CudaIndex ?? -1) && g.VramGb < 8))
                panel.Children.Add(new TextBlock { Text = L.T("gpu.strata.small"), Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap });
            return Row(L.T("gpu.strata"), "help.gpu", panel);
        }

        var combo = new ComboBox { ItemsSource = all.Select(g => g.Label).ToList(), SelectedIndex = all.FindIndex(g => g.Key == _env!.Gpu?.Key), MinWidth = 320 };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0) return;
            ModelSettings.SaveGpu(all[combo.SelectedIndex].Key);
            changed();
        };
        return Row(L.T("gpu.pick"), "help.gpu", combo);
    }

    // ------------------------------------------------------------ per-framework options
    Control BuildParams()
    {
        var fw = Frameworks.Current;
        var values = Parameters.Load(fw);
        var mono = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace");
        var command = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontFamily = mono };
        var status = Muted("");
        void Refresh() => command.Text = Launch.Build(fw, card: _env?.Gpu);
        void Store(Param p, string? value)
        {
            status.Text = Parameters.Set(fw, p, value) ? L.T("params.saved") : L.T("params.bad", p.Key, p.Hint);
            Refresh();
        }
        void Reload() => Dispatcher.UIThread.Post(() => Show(PageKind.Params, false));

        var rows = new StackPanel { Spacing = 10 };
        foreach (var p in Parameters.For(fw))
        {
            Control editor;
            var current = values.GetValueOrDefault(p.Key);
            if (p.Kind == ParamKind.Choice)
            {
                var items = p.Choices!.Prepend(L.T("params.default")).ToList();
                var box = new ComboBox { ItemsSource = items, SelectedIndex = current == null ? 0 : items.IndexOf(current), MinWidth = 220 };
                box.SelectionChanged += (_, _) => Store(p, box.SelectedIndex <= 0 ? null : items[box.SelectedIndex]);
                editor = box;
            }
            else if (p.Kind == ParamKind.Switch)
            {
                var toggle = new ToggleSwitch { OnContent = "on", OffContent = L.T("params.default"), IsChecked = current == "on" };
                toggle.IsCheckedChanged += (_, _) => Store(p, toggle.IsChecked == true ? "on" : null);
                editor = toggle;
            }
            else
            {
                var box = new TextBox { Text = current, PlaceholderText = p.Hint, Width = 220 };
                box.TextChanged += (_, _) =>
                {
                    var text = box.Text?.Trim() ?? "";
                    if (text == (Parameters.Load(fw).GetValueOrDefault(p.Key) ?? "")) return;
                    Store(p, text);
                    box.Foreground = text.Length == 0 || p.IsValid(text) ? Brushes.White : Brushes.IndianRed;
                };
                editor = box;
            }
            var name = new StackPanel
            {
                Width = 300,
                Children =
                {
                    new TextBlock { Text = p.Key, FontFamily = mono, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = p.Help, FontSize = 11, Opacity = .65, TextWrapping = TextWrapping.Wrap },
                },
            };
            rows.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { name, editor } });
        }

        var copy = new Button { Content = L.T("hub.copy") }; copy.Classes.Add("primary");
        copy.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clip) { await clip.SetTextAsync(command.Text ?? ""); status.Text = L.T("hub.copied"); }
        };
        var reset = new Button { Content = L.T("params.reset") }; reset.Classes.Add("ghost");
        reset.Click += (_, _) => { Parameters.Reset(fw); Reload(); };
        var actions = new WrapPanel { Children = { copy, new Panel { Width = 10 }, reset } };
        if (fw.Id == "ollama")
        {
            var apply = new Button { Content = L.T("params.apply") }; apply.Classes.Add("ghost");
            apply.Click += (_, _) =>
            {
                var env = Launch.OllamaEnv();
                status.Text = env.Count == 0 ? L.T("log.nothing") : string.Join(Environment.NewLine, Optimizer.Apply(env));
            };
            actions.Children.Add(new Panel { Width = 10 });
            actions.Children.Add(apply);
        }
        Refresh();

        var top = Card(L.T("lbl.framework"), "help.framework",
            Row(L.T("lbl.framework"), "help.framework", FrameworkBox(Reload)), Muted(fw.Note), GpuPicker(Reload));
        return Page(L.T("menu.params"), L.T("params.desc"), null, top,
            ServerCard(),
            Card(L.T("params.command"), null, command, actions, status),
            Card(L.T("params.options"), "help.params", rows));
    }

    /// <summary>The "framework and model" block on the build pages.</summary>
    Control FrameworkCard(string? task)
    {
        var info = new StackPanel { Spacing = 8 };
        var gpus = new ContentControl();
        void Refresh()
        {
            gpus.Content = GpuPicker(() => Dispatcher.UIThread.Post(Refresh));
            var fw = Frameworks.Current;
            var chosen = ModelSettings.Load();
            var model = chosen ?? (fw.Id == "ollama" && _env != null ? $"{ModelAdvisor.Recommend(_env).Tag}  ({L.T("models.auto")})" : L.T("models.pick"));
            info.Children.Clear();
            info.Children.Add(Muted(fw.Note));
            if (Installers.Find(fw.Id) is { Installed: false, Unsupported: false })
                info.Children.Add(new TextBlock { Text = L.T("inst.hint"), Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap });
            if (fw.AppleOnly && _env is { IsAppleSilicon: false })
                info.Children.Add(new TextBlock { Text = L.T("fw.apple"), Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap });
            info.Children.Add(Row(L.T("lbl.model"), null, new TextBlock { Text = model, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 620 }));
        }
        Refresh();

        var browse = new Button { Content = L.T("btn.browse"), HorizontalAlignment = HorizontalAlignment.Left };
        browse.Classes.Add("ghost");
        browse.Click += (_, _) =>
        {
            if (task != null) _hub.Query.Task = task;
            _hub.Searched = false; _hub.Selected = null;
            Show(PageKind.Browse);
        };
        return Card(L.T("sec.framework"), "help.framework", Row(L.T("lbl.framework"), "help.framework", FrameworkBox(Refresh)), gpus, info, browse);
    }

    Control BuildBrowse()
    {
        var q = _hub.Query;
        q.Format = Frameworks.Current.HfFilter;

        var active = new WrapPanel();
        var filters = new StackPanel { Spacing = 8 };
        var results = new StackPanel { Spacing = 6 };
        var detail = new StackPanel { Spacing = 8 };
        // shown right under the selected row, so the result list stays in view
        var detailBox = new Border { Child = detail, Padding = new Thickness(14, 10), CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.Parse("#30000000")) };
        var search = new TextBox { Text = q.Search, PlaceholderText = L.T("hub.search"), MinWidth = 380 };

        // ---------- data ----------
        async void Run(bool more = false)
        {
            if (more && _hub.Next == null) return;
            var version = ++_hub.Version;
            q.Search = search.Text?.Trim();
            _hub.Loading = true; _hub.Error = null; _hub.Searched = true; _hub.DroppedTask = false;
            if (!more) { _hub.Results.Clear(); _hub.Selected = null; RefreshDetail(); }
            RefreshActive(); RefreshResults();
            try
            {
                List<HfModel> models; string? next; var dropped = false;
                if (more) (models, next) = await HuggingFace.SearchAsync(_hub.Next!);
                else (models, next, dropped) = await HuggingFace.FindAsync(q);
                if (version != _hub.Version) return;          // a newer search replaced this one
                if (dropped) { _hub.DroppedTask = true; RefreshActive(); RefreshFilters(); }
                _hub.Results.AddRange(models); _hub.Next = next;
            }
            catch (Exception ex) { if (version != _hub.Version) return; _hub.Error = ex.Message; }
            _hub.Loading = false; RefreshResults();
        }

        async void Open(HfModel m)
        {
            var version = ++_hub.FileVersion;
            _hub.Selected = m; _hub.Variants = null; _hub.FilesError = null;
            RefreshResults(); RefreshDetail();
            try
            {
                var list = await HuggingFace.VariantsAsync(m.Id, Frameworks.Current.HfFilter);
                if (version != _hub.FileVersion) return;
                _hub.Variants = list;
            }
            catch (Exception ex) { if (version != _hub.FileVersion) return; _hub.FilesError = ex.Message; }
            RefreshDetail();
        }

        // ---------- active filters ----------
        void RefreshActive()
        {
            active.Children.Clear();
            var list = new (string? Value, Action Clear)[]
            {
                (q.Task, () => q.Task = null), (q.Library, () => q.Library = null), (q.Language, () => q.Language = null),
                (q.License, () => q.License = null), (q.Other, () => q.Other = null),
                (q.Size == null ? null : HuggingFace.Sizes.First(s => s.Value == q.Size).Label, () => q.Size = null),
            }.Where(x => x.Value != null).ToList();
            if (list.Count == 0) return;
            active.Children.Add(new TextBlock { Text = L.T("hub.active"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6), Opacity = .7 });
            foreach (var (value, clear) in list)
                active.Children.Add(Chip(value + "  ×", true, () => { clear(); RefreshFilters(); Run(); }));
            active.Children.Add(Chip(L.T("hub.clear"), false, () =>
            {
                q.Task = q.Library = q.Language = q.License = q.Other = q.Size = null; RefreshFilters(); Run();
            }));
        }

        // ---------- category menu ----------
        var find = new TextBox { PlaceholderText = L.T("hub.filterfind") };
        var tagPanel = new StackPanel { Spacing = 6 };
        List<HfTag>? tags = null;

        async void RefreshTags()
        {
            tagPanel.Children.Clear();
            find.IsVisible = _hub.Tab is "library" or "language" or "license";
            if (_hub.Tab == "size")
            {
                var w = new WrapPanel();
                foreach (var (value, label) in HuggingFace.Sizes)
                    w.Children.Add(Chip(label, q.Size == value, () => { q.Size = q.Size == value ? null : value; RefreshFilters(); Run(); }));
                tagPanel.Children.Add(Row(L.T("hub.tab.size"), "help.hubsize", new Panel()));
                tagPanel.Children.Add(w);
                return;
            }
            if (tags == null)
            {
                tagPanel.Children.Add(Muted(L.T("hub.loading")));
                try { tags = await HuggingFace.TagsAsync(); }
                catch (Exception ex) { tagPanel.Children.Clear(); tagPanel.Children.Add(Muted(L.T("hub.error", ex.Message))); return; }
                tagPanel.Children.Clear();
            }
            var type = _hub.Tab == "task" ? "pipeline_tag" : _hub.Tab;
            var current = _hub.Tab switch { "task" => q.Task, "library" => q.Library, "language" => q.Language, "license" => q.License, _ => q.Other };
            var needle = find.IsVisible ? find.Text?.Trim() ?? "" : "";
            var items = tags.Where(t => t.Type == type && (needle.Length == 0 || t.Label.Contains(needle, StringComparison.OrdinalIgnoreCase) || t.Id.Contains(needle, StringComparison.OrdinalIgnoreCase)))
                            .Take(60).ToList();

            Control Chips(IEnumerable<HfTag> group)
            {
                var w = new WrapPanel();
                foreach (var t in group)
                    w.Children.Add(Chip(t.Label, current == t.Id, () =>
                    {
                        var v = current == t.Id ? null : t.Id;
                        switch (_hub.Tab) { case "task": q.Task = v; break; case "library": q.Library = v; break; case "language": q.Language = v; break; case "license": q.License = v; break; default: q.Other = v; break; }
                        RefreshFilters(); Run();
                    }));
                return w;
            }

            if (_hub.Tab == "task")
                foreach (var g in new[] { "multimodal", "cv", "nlp", "audio", "tabular", "rl", "other" })
                {
                    var group = items.Where(t => (t.Group ?? "other") == g).ToList();
                    if (group.Count == 0) continue;
                    tagPanel.Children.Add(new TextBlock { Text = HuggingFace.GroupName(g), FontSize = 12, Opacity = .6, FontWeight = FontWeight.SemiBold });
                    tagPanel.Children.Add(Chips(group));
                }
            else tagPanel.Children.Add(Chips(items));
        }

        void RefreshFilters()
        {
            filters.Children.Clear();
            var tabs = new WrapPanel();
            foreach (var t in new[] { "task", "library", "language", "license", "size", "other" })
                tabs.Children.Add(Chip(L.T("hub.tab." + t), _hub.Tab == t, () => { _hub.Tab = t; find.Text = ""; RefreshFilters(); }));
            filters.Children.Add(tabs);
            var bar = new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#33FFFFFF")) };
            filters.Children.Add(bar);
            filters.Children.Add(find);
            filters.Children.Add(new ScrollViewer { Content = tagPanel, MaxHeight = 520 });
            RefreshTags();
        }
        find.TextChanged += (_, _) => { if (find.IsVisible) RefreshTags(); };

        // ---------- results ----------
        void RefreshResults()
        {
            results.Children.Clear();
            if (_hub.DroppedTask) results.Children.Add(Muted(L.T("hub.dropped")));
            if (_hub.Error != null) results.Children.Add(Muted(L.T("hub.error", _hub.Error)));
            foreach (var m in _hub.Results)
            {
                var meta = new List<string>();
                if (m.Task != null) meta.Add(m.Task);
                meta.Add($"{L.Pick("下載", "downloads")} {Count(m.Downloads)}");
                meta.Add($"{L.Pick("喜歡", "likes")} {Count(m.Likes)}");
                if (m.License != null) meta.Add(m.License);
                if (m.Updated != null) meta.Add(m.Updated.Value.ToString("yyyy-MM-dd"));
                var row = new Button
                {
                    Content = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = m.Id, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                            new TextBlock { Text = string.Join("  ·  ", meta), FontSize = 11, Opacity = .65, TextWrapping = TextWrapping.Wrap },
                        },
                    },
                };
                Avalonia.Automation.AutomationProperties.SetName(row, m.Id);
                row.Classes.Add("row"); if (_hub.Selected?.Id == m.Id) row.Classes.Add("on");
                row.Click += (_, _) => Open(m);
                results.Children.Add(row);
                if (_hub.Selected?.Id == m.Id) results.Children.Add(detailBox);
            }
            if (_hub.Loading) results.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 4 });
            else if (_hub.Results.Count == 0 && _hub.Error == null) results.Children.Add(Muted(L.T("hub.none")));
            else if (_hub.Next != null) results.Children.Add(Chip(L.T("hub.more"), false, () => Run(more: true)));
        }

        // ---------- builds of the selected model ----------
        void RefreshDetail()
        {
            detail.Children.Clear();
            var m = _hub.Selected;
            if (m == null) return;
            var fw = Frameworks.Current;
            if (_hub.FilesError != null) { detail.Children.Add(Muted(L.T("hub.error", _hub.FilesError))); return; }
            if (_hub.Variants == null) { detail.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 4 }); return; }
            if (_hub.Variants.Count == 0) { detail.Children.Add(Muted(L.T("hub.nofiles", fw.HfFilter.ToUpperInvariant()))); return; }

            var command = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace") };
            var status = Muted("");
            var review = new StackPanel();
            foreach (var v in _hub.Variants)
            {
                var fits = _env != null && v.Fits(_env, fw.Id);
                var line = new WrapPanel { ItemSpacing = 10, LineSpacing = 6 }; // buttons wrap instead of being cut off
                line.Children.Add(new TextBlock { Text = v.Quant ?? v.Name, MinWidth = 110, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                line.Children.Add(new TextBlock { Text = $"{v.SizeGb:0.#} GB", Width = 70, VerticalAlignment = VerticalAlignment.Center });
                line.Children.Add(new TextBlock { Text = fits ? L.T("models.fit") : L.T("models.nofit"), Width = 70, Foreground = fits ? Brushes.MediumSeaGreen : Brushes.IndianRed, VerticalAlignment = VerticalAlignment.Center });
                line.Children.Add(Chip(L.T("hub.use"), false, () =>
                {
                    ModelSettings.Save(fw.ModelRef(m.Id, v.Quant), fw.Id);
                    command.Text = fw.Command(m.Id, v.Quant);
                    status.Text = L.T("models.set", fw.ModelRef(m.Id, v.Quant));
                }));
                line.Children.Add(Chip(L.T("hub.copy"), false, async () =>
                {
                    command.Text = fw.Command(m.Id, v.Quant);
                    if (TopLevel.GetTopLevel(this)?.Clipboard is { } clip) { await clip.SetTextAsync(command.Text); status.Text = L.T("hub.copied"); }
                }));
                line.Children.Add(Chip(L.T("dl.button"), false, () =>
                {
                    review.Children.Clear();
                    if (Downloads.For(fw, m.Id, v) is not { } dl) { status.Text = L.T("dl.auto"); return; }
                    command.Text = dl.Script;
                    var ok = new Button { Content = L.T("dl.confirm") }; ok.Classes.Add("primary");
                    ok.Click += async (_, _) =>
                    {
                        review.Children.Clear();
                        try
                        {
                            Downloads.Remember(fw, m.Id, v, dl);
                            if (Scripts.OpenWindow("download", dl.Script)) { status.Text = L.T("dl.started"); return; }
                            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clip) { await clip.SetTextAsync(dl.Script); status.Text = L.T("hub.copied"); }
                        }
                        catch (Exception ex) { status.Text = ex.Message; }
                    };
                    status.Text = L.T("dl.review", v.SizeGb);
                    review.Children.Add(ok);
                }));
                detail.Children.Add(line);
                if (v.Files > 1 && fw.HfFilter == "gguf") detail.Children.Add(new TextBlock { Text = L.T("hub.split"), FontSize = 11, Foreground = Brushes.Orange });
            }
            if (fw.Id == "strata") detail.Children.Add(Muted(L.T("help.stratafit")));
            detail.Children.Add(command);
            detail.Children.Add(status);
            detail.Children.Add(review);
        }

        // ---------- top bar ----------
        search.KeyDown += (_, e) => { if (e.Key == Key.Enter) Run(); };
        var go = new Button { Content = L.T("hub.go") }; go.Classes.Add("primary");
        go.Click += (_, _) => Run();
        var sort = new ComboBox { ItemsSource = HuggingFace.Sorts.Select(HuggingFace.SortName).ToList(), SelectedIndex = Array.IndexOf(HuggingFace.Sorts, q.Sort), MinWidth = 160 };
        sort.SelectionChanged += (_, _) => { if (sort.SelectedIndex >= 0) { q.Sort = HuggingFace.Sorts[sort.SelectedIndex]; Run(); } };
        var gpus = new ContentControl();
        void RefreshGpus() => gpus.Content = GpuPicker(() => Dispatcher.UIThread.Post(() => { RefreshGpus(); RefreshDetail(); }));
        RefreshGpus();
        var framework = FrameworkBox(() => { q.Format = Frameworks.Current.HfFilter; RefreshGpus(); Run(); });

        var top = Card(L.T("hub.go"), "help.framework",
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { search, go } },
            new WrapPanel { Children = { Row(L.T("lbl.framework"), null, framework), new Panel { Width = 20 }, Row(L.T("hub.sort"), null, sort) } },
            gpus,
            active);

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("300,16,*") };
        var left = Card(L.T("hub.filters"), "help.hubfilter", filters);
        left.VerticalAlignment = VerticalAlignment.Top;
        var right = Card(L.T("hub.results"), "help.hubfiles", Muted(L.T("hub.pick")), results);
        right.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(left, 0); Grid.SetColumn(right, 2);
        columns.Children.Add(left); columns.Children.Add(right);

        RefreshFilters(); RefreshActive(); RefreshResults(); RefreshDetail();
        if (!_hub.Searched) Dispatcher.UIThread.Post(() => Run());

        return Page(L.T("menu.hub"), L.T("hub.desc"), null, top, columns);
    }
}
