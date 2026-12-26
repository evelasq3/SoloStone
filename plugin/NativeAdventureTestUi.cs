#if !SOLOSTONE_RELEASE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hearthstone.UI;
using UnityEngine;

// Sample the native controls, including widget-generated DontSave hitboxes.
internal static class NativeAdventureTestUi
{
    internal sealed class Detail
    {
        internal string Label, Diagnostic;
        internal bool? Selected;
    }

    private static object Field(object owner, string name) => NativePackTestUi.Field(owner, name);
    private static IEnumerable<T> Items<T>(object owner, string name) => Field(owner, name) as IEnumerable<T> ?? Enumerable.Empty<T>();
    private static string Number(long id) => id.ToString(CultureInfo.InvariantCulture);
    private static string CardId(long id)
    {
        string card = id > 0 && id <= int.MaxValue ? GameUtils.TranslateDbIdToCardId((int)id, false) : null;
        return string.IsNullOrEmpty(card) ? null : card;
    }

    private static PegUIElement Peg(Clickable clickable) => !Active(clickable) ? null
        : Field(clickable, "m_pegUiElement") as PegUIElement ?? clickable.GetComponent<PegUIElement>();

    private static bool Active(Component widget) => widget != null && widget.gameObject.activeInHierarchy;

    internal static void Name(UiSnapshot snapshot, Action<PegUIElement, string> name,
        List<PegUIElement> controls, List<PegUIElementProxy> proxies, Dictionary<PegUIElement, Detail> details)
    {
        if (snapshot.Scene != "ADVENTURE") return;
        var scene = AdventureScene.Get();
        if (!Active(scene)) return;
        var current = Field(scene, "m_CurrentSubScene") as GameObject;
        var root = current != null && current.activeInHierarchy ? current : scene.gameObject;
        var ids = new HashSet<string>(StringComparer.Ordinal);

        void ReadWidget<T>(T widget, Action<T> read) where T : Component
        {
            try { if (Active(widget)) read(widget); }
            catch (Exception error)
            {
                string type = typeof(T).Name;
                snapshot.Elements.Add(new UiElement { Id = "diag:adventureWidgetFault", Type = type, Path = "",
                    Diag = type + " " + error.GetType().Name + ": " + error.Message });
            }
        }

        void ReadWidgets<T>(IEnumerable<T> widgets, Action<T> read) where T : Component
        {
            foreach (var widget in widgets) ReadWidget(widget, read);
        }

        IEnumerable<PegUIElement> Elements(GameObject owner)
        {
            var elements = new HashSet<PegUIElement>(owner.GetComponentsInChildren<PegUIElement>(false).Where(Active));
            ReadWidgets(owner.GetComponentsInChildren<Clickable>(false), clickable =>
            {
                var element = Peg(clickable);
                if (Active(element)) elements.Add(element);
            });
            return elements;
        }

        void Walk(GameObject owner)
        {
            if (owner == null || !owner.activeInHierarchy) return;
            controls.AddRange(Elements(owner));
            proxies.AddRange(owner.GetComponentsInChildren<PegUIElementProxy>(false));
        }

        void Add(object native, string id, Detail detail = null)
        {
            PegUIElement element = native as PegUIElement;
            if (element == null && native is Clickable clickable) element = Peg(clickable);
            GameObject owner = native as GameObject;
            if (owner == null && native is Component component && component != null) owner = component.gameObject;
            if (owner != null && owner.activeInHierarchy)
            {
                if (element == null) element = owner.GetComponent<PegUIElement>() ?? Peg(owner.GetComponent<Clickable>());
                if (element == null)
                {
                    var candidates = Elements(owner).Take(2).ToArray();
                    if (candidates.Length == 1) element = candidates[0];
                }
                if (element != null) Walk(owner);
            }
            if (element == null || !element.gameObject.activeInHierarchy || details.ContainsKey(element)
                || !ids.Add(id.ToLowerInvariant())) return;
            name(element, id.ToLowerInvariant());
            controls.Add(element);
            details.Add(element, detail ?? new Detail());
        }

        Walk(scene.gameObject);
        if (root != scene.gameObject) Walk(root);
        ReadWidgets(root.GetComponentsInChildren<AdventureChooserTray>(false), tray =>
        {
            ReadWidgets(tray.GetComponentsInChildren<AdventureChooserButton>(false), widget =>
            {
                if (Field(widget, "m_AdventureId") is AdventureDbId adventure && (int)adventure > 0)
                    Add(widget, "adventure.chooser.adv." + Number((int)adventure));
            });
            ReadWidgets(tray.GetComponentsInChildren<AdventureChooserSubButton>(false), widget =>
            {
                if (Field(widget, "m_TargetAdventure") is AdventureDbId adventure && Field(widget, "m_TargetMode") is AdventureModeDbId mode)
                    Add(widget, "adventure.chooser.mode." + Number((int)adventure) + "." + Number((int)mode));
            });
            Add(tray.m_ChooseButton, "adventure.chooser.choose");
            Add(tray.m_BackButton, "adventure.chooser.back");
        });

        ReadWidgets(root.GetComponentsInChildren<AdventureLocationSelectBook>(false), book =>
        {
            Add(Field(book, "m_bookCover"), "adventure.book.cover");
            Add(Field(book, "m_playButton"), "adventure.book.play");
            Add(Field(book, "m_anomalyModeButton"), "adventure.book.anomaly");
            var manager = book.m_BookPageManager;
            ReadWidget(manager, pages =>
            {
                Add(pages.m_pageLeftClickableRegion, "adventure.book.page.prev");
                Add(pages.m_pageRightClickableRegion, "adventure.book.page.next");
                var displayed = new List<(AdventureBookPageDisplay Page, bool Shown)>();
                foreach (var page in pages.GetComponentsInChildren<AdventureBookPageDisplay>(false))
                    ReadWidget(page, widget => displayed.Add((widget, Field(widget, "<IsShown>k__BackingField") is true)));
                foreach (var page in displayed.OrderByDescending(entry => entry.Shown))
                    ReadWidget(page.Page, NameChapters);
            });
            // Some book prefabs supply their own Back, Done, or completion polaroid controls.
            ReadWidgets(Elements(root), element =>
            {
                switch (element.gameObject.name)
                {
                    case "BackButton": case "ExitButton": Add(element, "adventure.book.back"); break;
                    case "DoneButton": Add(element, "adventure.book.done"); break;
                }
                if (element.gameObject.name == "Clickable" && HasAncestor(element.transform, "AdventureBookPolaroid"))
                    Add(element, "adventure.book.popup.dismiss");
            });
        });

        void NameChapters(AdventureBookPageDisplay page)
        {
            if (Field(page, "m_chapterButtonClickablesNameMap") is not IEnumerable<KeyValuePair<string, Clickable>> chapters) return;
            int index = 0;
            foreach (var chapter in chapters.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                string key = chapter.Key;
                if (string.IsNullOrEmpty(key) || key.Any(c => !char.IsLetterOrDigit(c) && c != '_' && c != '-'))
                    key = Number(index);
                ReadWidget(chapter.Value, button => Add(button, "adventure.book.chapter." + key));
                index++;
            }
        }

        ReadWidget(GuestHeroPickerTrayDisplay.Get(), heroes =>
        {
            Walk(heroes.gameObject);
            Add(Field(heroes, "m_playButton"), "adventure.hero.play");
            Add(heroes.m_backButton, "adventure.hero.back");
            int index = 0;
            foreach (var hero in Items<HeroPickerButton>(heroes, "m_heroButtons")
                .Concat(heroes.GetComponentsInChildren<HeroPickerButton>(false)).Distinct())
            {
                ReadWidget(hero, widget =>
                {
                    string card = CardId(widget.HeroCardDbId);
                    Add(widget, "adventure.hero." + (card ?? Number(index)), new Detail {
                        Selected = widget.IsSelected(), Diagnostic = "locked=" + widget.IsLocked() + " cardId=" + card
                    });
                });
                index++;
            }
        });

        AdventureDungeonCrawlPlayMat mat = null;
        ReadWidget(AdventureDungeonCrawlDisplay.Get(), crawl =>
        {
            Walk(crawl.gameObject);
            Add(crawl.m_BackButton, "adventure.crawl.back");
            Add(Field(crawl, "m_retireButton"), "adventure.crawl.retire");
            Add(crawl.m_ShowDeckButton, "adventure.crawl.deck");
            ReadWidget(crawl.m_playMat, playMat =>
            {
                mat = playMat;
                Walk(mat.gameObject);
                Add(Field(mat, "m_playButton"), "adventure.crawl.play");
                ReadWidgets(Elements(mat.gameObject), element =>
                {
                    if (!HasAncestor(element.transform, "AdventureTreasureCardInspect")) return;
                    if (element.gameObject.name == "Dismisser") Add(element, "adventure.loadout.treasure.dismiss");
                    else if (HasAncestor(element.transform, "ChooseContainer")) Add(element, "adventure.loadout.treasure.choose");
                });
                var offer = NativeRunModes.ShownOfferForTest();
                int index = 0;
                var rewards = Items<AdventureDungeonCrawlRewardOption>(mat, "m_rewardOptions").ToArray();
                if (rewards.Length == 0)
                {
                    var positioned = new List<(AdventureDungeonCrawlRewardOption Widget, float X)>();
                    foreach (var reward in mat.GetComponentsInChildren<AdventureDungeonCrawlRewardOption>(false))
                        ReadWidget(reward, widget => positioned.Add((widget, widget.transform.position.x)));
                    rewards = positioned.OrderBy(entry => entry.X).Select(entry => entry.Widget).ToArray();
                }
                foreach (var reward in rewards)
                {
                    ReadWidget(reward, widget =>
                    {
                        var option = offer?.Options.ElementAtOrDefault(index);
                        var cards = option == null ? widget.GetOptionData().options?.Select(CardId) ?? Enumerable.Empty<string>()
                            : new[] { option.Title }.Concat(option.Cards);
                        string label = string.Join(", ", cards.Where(id => id != null).Distinct().Select(NativeRunModes.TestCardName));
                        Add(widget.m_chooseButton, "adventure.reward." + Number(index), new Detail { Label = label });
                    });
                    index++;
                }
            });
        });
        if (!Active(mat)) mat = null;
        Options("heropower", Items<AdventureOptionWidget>(mat, "m_heroPowerOptions"),
            root.GetComponentsInChildren<AdventureDungeonCrawlHeroPowerOption>(false));
        Options("deck", Items<AdventureOptionWidget>(mat, "m_deckOptions"),
            root.GetComponentsInChildren<AdventureDungeonCrawlDeckOption>(false));
        Options("treasure", Items<AdventureDungeonCrawlTreasureOption>(mat, "m_treasureSatchelOptions"),
            root.GetComponentsInChildren<AdventureDungeonCrawlTreasureOption>(false));

        void Options(string kind, IEnumerable<AdventureOptionWidget> listed, IEnumerable<AdventureOptionWidget> discovered)
        {
            int index = 0;
            foreach (var option in listed.Concat(discovered).Distinct())
            {
                ReadWidget(option, widget =>
                {
                    long dbId = Field(widget, "m_databaseId") is long id ? id : 0;
                    string value = kind == "deck" ? (dbId > 0 ? Number(dbId) : null) : CardId(dbId);
                    var model = widget.GetDataModel();
                    Add(Field(widget, "m_clickable"), "adventure.loadout." + kind + "." + (value ?? Number(index)), new Detail {
                        Label = model?.Name, Selected = model?.IsSelectedOption,
                        Diagnostic = (kind == "deck" ? "deckId=" : "cardId=") + value + " locked=" + model?.Locked
                    });
                });
                index++;
            }
        }

        ReadWidgets(root.GetComponentsInChildren<AdventureBonusChallengeDisplay>(false), bonus =>
        {
            Add(bonus.m_playButton, "adventure.bonus.play");
            Add(bonus.m_backButton, "adventure.bonus.back");
        });
    }

    private static bool HasAncestor(Transform transform, string prefix)
    {
        for (Transform cur = transform; cur != null; cur = cur.parent)
            if (cur.name.StartsWith(prefix, StringComparison.Ordinal)) return true;
        return false;
    }
}
#endif
