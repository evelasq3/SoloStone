using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hearthstone.DataModels;
using Hearthstone.Store;

// Hearthstone 37.2 added premium variant IDs. Offline profiles have a single
// variant per premium, so every variant input is zero.
internal static class NativeClientApi
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static MethodInfo Require(Type owner, string name, Type result, Type[] parameters)
    {
        var method = owner.GetMethod(name, Declared, null, parameters, null);
        return method != null && method.GetMethodBody() != null && (result == null || method.ReturnType == result)
            && method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameters)
            ? method
            : throw new MissingMethodException(owner.FullName, name);
    }

    private static readonly Type Premium = typeof(TAG_PREMIUM);
    private static readonly Type Text = typeof(string);
    private static readonly Type Number = typeof(int);
    private static readonly Type Flag = typeof(bool);

    internal static int SlotCount(this CollectionDeckSlot slot, TAG_PREMIUM premium) => slot.GetCount(premium, 0);

    internal static void SetSlotCount(this CollectionDeckSlot slot, int value, TAG_PREMIUM premium) =>
        slot.SetCount(value, premium, 0);

    private static readonly Lazy<MethodInfo> add = new Lazy<MethodInfo>(() =>
        Require(typeof(CollectionDeck), "AddCard", Flag,
            new[] { Text, Premium, Number, Flag, typeof(EntityDef), typeof(DeckRule.RuleType[]) }));
    internal static MethodInfo AddCardMethod => add.Value;

    private static readonly Lazy<MethodInfo> canAddCard = new Lazy<MethodInfo>(() =>
        Require(typeof(CollectionDeck), "CanAddCard", Flag,
            new[] { typeof(EntityDef), Premium, Number, typeof(DeckRule.RuleType[]) }));
    internal static MethodInfo CanAddCardMethod => canAddCard.Value;

    private static readonly Lazy<MethodInfo> rulesetCanAddSingle = new Lazy<MethodInfo>(() =>
        Require(typeof(DeckRuleset), nameof(DeckRuleset.CanAddToDeck), Flag, new[]
        {
            typeof(EntityDef), Premium, Number, typeof(CollectionDeck),
            typeof(RuleInvalidReason).MakeByRefType(), typeof(DeckRule).MakeByRefType(), typeof(DeckRule.RuleType[])
        }));
    internal static MethodInfo RulesetCanAddSingleMethod => rulesetCanAddSingle.Value;

    private static readonly Lazy<MethodInfo> rulesetCanAddList = new Lazy<MethodInfo>(() =>
        Require(typeof(DeckRuleset), nameof(DeckRuleset.CanAddToDeck), Flag, new[]
        {
            typeof(EntityDef), Premium, Number, typeof(CollectionDeck),
            typeof(List<RuleInvalidReason>).MakeByRefType(), typeof(List<DeckRule>).MakeByRefType(), typeof(DeckRule.RuleType[])
        }));
    internal static MethodInfo RulesetCanAddListMethod => rulesetCanAddList.Value;

    internal static bool AddDeckCard(this CollectionDeck deck, string id, TAG_PREMIUM premium, bool allowInvalid = false, EntityDef entity = null) =>
        deck.AddCard(id, premium, 0, allowInvalid, entity, Array.Empty<DeckRule.RuleType>());

    internal static CollectionDeckSlot InsertDeckSlot(this CollectionDeck deck, string id, TAG_PREMIUM premium, bool owned, int count) =>
        deck.InsertSlotWithCard(id, premium, 0, owned, count);

#if !SOLOSTONE_RELEASE
    internal static bool CanAddOwnedCard(this CollectionDeck deck, string id, TAG_PREMIUM premium) =>
        deck.CanCardBeAddedAsOwned(id, premium, 0);
#endif

    internal static int CollectionCopies(this CollectionManager manager, string id, TAG_PREMIUM premium) =>
        manager.GetNumCopiesInCollection(id, premium, 0);

    internal static int TrialCopies(this CollectionManager manager, string id, TAG_PREMIUM premium) =>
        manager.GetTrialCardCount(id, premium, 0);

#if !SOLOSTONE_RELEASE
    internal static bool InCollection(this CollectionManager manager, string id, TAG_PREMIUM premium) =>
        manager.IsCardInCollection(id, premium, 0);
#endif

    internal static CollectibleCard CollectionCard(this CollectionManager manager, string id, TAG_PREMIUM premium) =>
        manager.GetCard(id, premium, 0);

    private static readonly Lazy<MethodInfo> price = new Lazy<MethodInfo>(() =>
        Require(typeof(CraftingManager), "GetCardValue", typeof(NetCache.CardValue),
            new[] { Text, Premium, Number, typeof(CardValueDbfRecord).MakeByRefType() }));
    private static readonly Lazy<MethodInfo> craft = new Lazy<MethodInfo>(() =>
        Require(typeof(CraftingManager), "CanCraftCardRightNow", typeof(CraftingManager.CanCraftCardResult),
            new[] { typeof(EntityDef), Premium, Number }));
    private static readonly Lazy<MethodInfo> upgrade = new Lazy<MethodInfo>(() =>
        Require(typeof(CraftingManager), "CanUpgradeCardToGolden", typeof(CraftingManager.CanCraftCardResult),
            new[] { Text, Premium, Number, typeof(EntityDef) }));
    private static readonly Lazy<MethodInfo> craftEvent = new Lazy<MethodInfo>(() =>
        Require(typeof(CraftingUI), "IsCraftingEventForCardActive", Flag,
            new[] { Text, Premium, Number, Flag.MakeByRefType() }));

    internal static MethodInfo CraftPriceMethod => price.Value;
    internal static MethodInfo CanCraftMethod => craft.Value;
    internal static MethodInfo CanUpgradeMethod => upgrade.Value;
    internal static MethodInfo CraftEventMethod => craftEvent.Value;

    internal static bool ShownCard(this CraftingManager manager, out EntityDef entity, out TAG_PREMIUM premium) =>
        manager.GetShownCardInfo(out entity, out premium, out _);

    internal static NetCache.CardValue CraftPrice(string id, TAG_PREMIUM premium) =>
        CraftingManager.GetCardValue(id, premium, 0, out _);

    internal static CraftingManager.CanCraftCardResult CanCraftCard(this CraftingManager manager, EntityDef entity, TAG_PREMIUM premium) =>
        manager.CanCraftCardRightNow(entity, premium, 0);

    internal static CraftingManager.CanCraftCardResult CanUpgradeCard(this CraftingManager manager, string id, TAG_PREMIUM premium, EntityDef entity) =>
        manager.CanUpgradeCardToGolden(id, premium, 0, entity);

    // The standard GOLD initializer refuses while virtual currency is off outside the shop.
    internal static RewardItemDataModel CurrencyReward(RewardItemType type, int quantity) =>
        new RewardItemDataModel { ItemType = type, Quantity = quantity,
            Currency = new PriceDataModel { Currency = RewardUtils.RewardItemTypeToCurrencyType(type), Amount = quantity,
                DisplayText = quantity.ToString() } };

    internal static RewardItemDataModel BoosterReward(int boosterId, int quantity)
    {
        var item = new RewardItemDataModel { ItemType = RewardItemType.BOOSTER, Quantity = quantity, ItemId = boosterId };
        if (!InitializeReward(item, TAG_RARITY.INVALID, TAG_PREMIUM.NORMAL, out string reason))
            throw new InvalidOperationException("Booster reward: " + reason);
        return item;
    }

    internal static bool InitializeReward(RewardItemDataModel item, TAG_RARITY rarity, TAG_PREMIUM premium, out string reason) =>
        RewardUtils.InitializeRewardItemDataModel(item, rarity, premium, 0, out reason);

    internal static CardRewardData CardReward(string id, TAG_PREMIUM premium, int quantity) =>
        new CardRewardData(id, premium, quantity, false, 0);

    private static readonly Lazy<MethodInfo> portraitTexture = new Lazy<MethodInfo>(() =>
        Require(typeof(CardDef), "GetPortraitTexture", null, new[] { Premium, Number, Flag, Flag }));
    private static readonly Lazy<MethodInfo> portraitMaterial = new Lazy<MethodInfo>(() =>
        Require(typeof(CardDef), "GetPortraitMaterial", null, new[] { Premium, Number }));
    private static readonly Lazy<MethodInfo> deckCardBarPortrait = new Lazy<MethodInfo>(() =>
        Require(typeof(CardDef), "GetDeckCardBarPortrait", null, new[] { Premium, Number }));

    internal static object PortraitTexture(this CardDef definition, TAG_PREMIUM premium) =>
        portraitTexture.Value.Invoke(definition, new object[] { premium, 0, true, false });
    internal static object PortraitMaterial(this CardDef definition, TAG_PREMIUM premium) =>
        portraitMaterial.Value.Invoke(definition, new object[] { premium, 0 });
    internal static object DeckCardBarPortrait(this CardDef definition, TAG_PREMIUM premium) =>
        deckCardBarPortrait.Value.Invoke(definition, new object[] { premium, 0 });
#if !SOLOSTONE_RELEASE
    internal static string PortraitTexturePath(this CardDef definition, TAG_PREMIUM premium) =>
        definition.GetPortraitTexturePath(premium, 0, true, out _);
    internal static string PortraitMaterialPath(this CardDef definition, TAG_PREMIUM premium) =>
        definition.GetPortraitMaterialPath(premium, 0);
#endif

    internal static bool UpdateShopProduct(ProductDataService service, Network.Bundle bundle) =>
        service.UpdateServerProduct(bundle);
    internal static HashSet<long> ShopProductIds(ProductDataService service) =>
        service.KnownPmtIds;
    internal static void ReconcileShopProducts(ProductDataService service) =>
        service.RemoveInvalidProductInfos();

    internal static MethodInfo[] LuckyDrawRefreshMethods() =>
        new[] { Require(typeof(LuckyDrawButton), "RefreshData", Flag, Type.EmptyTypes) };
}
