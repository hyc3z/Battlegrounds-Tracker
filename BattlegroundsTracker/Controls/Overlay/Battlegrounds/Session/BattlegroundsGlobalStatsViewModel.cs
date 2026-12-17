using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using Hearthstone_Deck_Tracker.Utility;
using Hearthstone_Deck_Tracker.Utility.Assets;
using Hearthstone_Deck_Tracker.Utility.MVVM;
using static HearthDb.CardIds;

namespace Hearthstone_Deck_Tracker.Controls.Overlay.Battlegrounds.Session;

public class BattlegroundsBuffItemViewModel : ViewModel
{
	internal static readonly SolidColorBrush PositiveStatBrush = CreateFrozenBrush(0x8B, 0xD2, 0x86);
	internal static readonly SolidColorBrush ResourceGoldBrush = CreateFrozenBrush(0xFF, 0xD9, 0x66);
	internal static readonly SolidColorBrush NegativeStatBrush = CreateFrozenBrush(0xEC, 0x69, 0x69);

	private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
	{
		var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
		brush.Freeze();
		return brush;
	}

	public BattlegroundsBuffItemViewModel(string key, string name, string valueText, SolidColorBrush valueBrush, string? cardId)
	{
		Key = key;
		Apply(name, valueText, valueBrush, cardId);
	}

	public string Key { get; }

	public string Name
	{
		get => GetProp(string.Empty) ?? string.Empty;
		private set => SetProp(value);
	}

	public string ValueText
	{
		get => GetProp(string.Empty) ?? string.Empty;
		private set => SetProp(value);
	}

	public SolidColorBrush ValueBrush
	{
		get => GetProp(PositiveStatBrush) ?? PositiveStatBrush;
		private set => SetProp(value);
	}

	public string? CardId { get; private set; }

	public CardAssetViewModel? CardImage
	{
		get => GetProp<CardAssetViewModel?>(null);
		private set => SetProp(value);
	}

	public void Apply(string name, string valueText, SolidColorBrush valueBrush, string? cardId)
	{
		Name = name;
		ValueText = valueText;
		ValueBrush = valueBrush;

		if(CardId != cardId)
		{
			CardId = cardId;
			var card = string.IsNullOrEmpty(cardId) ? null : Database.GetCardFromId(cardId);
			CardImage = card != null ? new CardAssetViewModel(card, CardAssetType.Tile) : null;
		}
	}
}

public class BattlegroundsGlobalStatsViewModel : ViewModel
{
	private const GameTag BaconMaxGoldTag = (GameTag)3148;
	private const GameTag BaconVolumizerAttackBuffTag = (GameTag)4468;
	private const GameTag BaconVolumizerHealthBuffTag = (GameTag)4469;

	private static readonly string[] ElementalShopBuffCardIds =
	{
		NonCollectible.Neutral.ElementalShopBuffPlayerEnchantmentDnt,
		NonCollectible.Neutral.NomiKitchenNightmare_NomiPlayerEnchantDnt,
		NonCollectible.Neutral.NomiKitchenDreamDnt,
		NonCollectible.Neutral.NomiSticker_NomiStickerPlayerEnchantDnt,
		NonCollectible.Neutral.DazzlingLightspawn_DazzlingLightspawnPlayerEnchantDnt,
		NonCollectible.Neutral.DancingBarnstormer_DancingBarnstormerPlayerEnchantDnt,
		NonCollectible.Neutral.LivingAzerite_LivingAzeritePlayerEnchantDntEnchantment,
		NonCollectible.Neutral.DuneDweller_DuneDwellerPlayerEnchantDnt,
		NonCollectible.Neutral.AligntheElements_AlignTheElementsPlayerEnchDnt,
		NonCollectible.Neutral.BlazingGreasefire_BlazingGreasefirePlayerEnchantDnt,
	};

	private static readonly string[] TavernMinionShopBuffCardIds =
	{
		NonCollectible.Neutral.ShopBuffPlayerEnchantDnt,
		NonCollectible.Neutral.Felemental_FelementalPlayerEnchantDntEnchantment,
		NonCollectible.Neutral.StaffofEnrichment_StaffOfEnrichmentPlayerEnchantDntEnchantment,
		NonCollectible.Neutral.NetherConstruct_NetherConstructPlayerEnchantDnt,
		NonCollectible.Neutral.BigBrother_BigBrotherPlayerEnchDnt,
		NonCollectible.Neutral.Archimonde_AshenCorruptorPlayerEnchDnt,
		NonCollectible.Neutral.Improviser_ImproviserPlayerEnchantDnt,
		NonCollectible.Neutral.FelblazeLeader_FelblazeLeaderPlayerEnchantDnt,
		NonCollectible.Neutral.BloodGemBarrage_BloodGemBarragePlayerEnchDntEnchantment,
		NonCollectible.Neutral.CursedCrystal_CursedCrystalPlayerEnchDnt,
		NonCollectible.Neutral.ManariMessenger_ManariMessengerPlayerEnchantDnt,
		NonCollectible.Neutral.YoggSaronHopesEnd_MindflayerGogglesPlayerEnchantDntTavernBrawl,
	};

	private static readonly (string Key, string EnchantCardId, string IconCardId, string ZhLabel, string EnLabel)[] TribeShopBuffDefinitions =
	{
		("shop_demon", NonCollectible.Neutral.DemonShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.Felemental, "酒馆恶魔", "Tavern Demons"),
		("shop_beast", NonCollectible.Neutral.BeastShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.GoldrinnTheGreatWolf, "酒馆野兽", "Tavern Beasts"),
		("shop_dragon", NonCollectible.Neutral.DragonShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.TwilightHatchling_TwilightWhelpToken, "酒馆龙", "Tavern Dragons"),
		("shop_mech", NonCollectible.Neutral.MechShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.AutoAccelerator, "酒馆机械", "Tavern Mechs"),
		("shop_murloc", NonCollectible.Neutral.MurlocShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.Felemental, "酒馆鱼人", "Tavern Murlocs"),
		("shop_naga", NonCollectible.Neutral.NagaShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.DeepBlueCrooner, "酒馆纳迦", "Tavern Naga"),
		("shop_pirate", NonCollectible.Neutral.PirateShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.FreedealingGambler, "酒馆海盗", "Tavern Pirates"),
		("shop_quilboar", NonCollectible.Neutral.QuilboarShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.BloodGem1, "酒馆野猪人", "Tavern Quilboar"),
		("shop_undead", NonCollectible.Neutral.UndeadShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.NerubianDeathswarmer, "酒馆亡灵", "Tavern Undead"),
		("shop_all", NonCollectible.Neutral.MultiraceShopBuffPlayerEnchantmentDnt, NonCollectible.Neutral.Felemental, "酒馆融合怪", "Tavern All"),
		("shop_tier3", NonCollectible.Neutral.VoidPupTrainer_Tier3AndBelowShopBuffPlayerEnchantDnt, NonCollectible.Neutral.VoidPupTrainer, "酒馆≤3星", "Tavern Tier ≤3"),
	};

	private int _updateQueued;
	internal BattlegroundsBuffHistory<BuffSnapshot> History { get; private set; } = new();

	// The overlay can be hidden/reset independently of the match.
	internal void StartConnection() => History = new();

	public ObservableCollection<BattlegroundsBuffItemViewModel> Buffs { get; } = new();

	public string HeaderLabel => "全局属性";

	public string EmptyLabel => "暂无全局加成";

	public Visibility EmptyVisibility => Buffs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

	public Visibility ItemsVisibility => Buffs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

	public void ScheduleUpdate()
	{
		if(Interlocked.CompareExchange(ref _updateQueued, 1, 0) != 0)
			return;

		var dispatcher = Application.Current?.Dispatcher;
		if(dispatcher == null)
		{
			Interlocked.Exchange(ref _updateQueued, 0);
			return;
		}

		dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
		{
			Interlocked.Exchange(ref _updateQueued, 0);
			UpdateCore();
		}));
	}

	public void Update()
	{
		var dispatcher = Application.Current?.Dispatcher;
		if(dispatcher == null)
			return;

		if(dispatcher.CheckAccess())
			UpdateCore();
		else
			ScheduleUpdate();
	}

	public void Reset()
	{
		var dispatcher = Application.Current?.Dispatcher;
		if(dispatcher == null)
			return;

		if(dispatcher.CheckAccess())
		{
			ResetCore();
		}
		else
		{
			dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ResetCore));
		}
	}

	private void ResetCore()
	{
		if(Core.Game.IsChinaModuleActive)
			return;

		if(Buffs.Count > 0)
		{
			Buffs.Clear();
			NotifyCollectionStateChanged();
		}
	}

	private void UpdateCore()
	{
		var game = Core.Game;
		OnPropertyChanged(nameof(HeaderLabel));
		OnPropertyChanged(nameof(EmptyLabel));

		// During ChinaModule disconnect-reconnect, Entities are cleared until CREATE_GAME finishes
		// streaming the reconnected game state. Keep the previous buff rows on screen in the meantime
		// so the panel does not blink empty, then resume live updates once the snapshot is ready.
		if(game.IsChinaModuleActive && (game.PlayerEntity == null || !(game.GameEntity?.HasTag(GameTag.STEP) ?? false)))
			return;

		if(!game.IsBattlegroundsMatch)
		{
			if(Buffs.Count > 0)
			{
				Buffs.Clear();
				NotifyCollectionStateChanged();
			}
			return;
		}

		game.TryRestoreBattlegroundsHistory();
		var desired = BuildSnapshots(game, isZh: true);
		foreach(var row in History.Missing)
		{
			if(desired.All(x => x.Key != row.Key))
				desired.Add(new BuffSnapshot(row.Key, row.Name + "（断线前）", row.ValueText, row.Brush, row.CardId));
		}
		ApplySnapshots(desired);
	}

	private void ApplySnapshots(List<BuffSnapshot> desired)
	{
		var previousCount = Buffs.Count;

		for(var i = Buffs.Count - 1; i >= 0; i--)
		{
			var key = Buffs[i].Key;
			if(desired.All(d => d.Key != key))
				Buffs.RemoveAt(i);
		}

		for(var targetIndex = 0; targetIndex < desired.Count; targetIndex++)
		{
			var snap = desired[targetIndex];
			var existingIndex = -1;
			for(var j = targetIndex; j < Buffs.Count; j++)
			{
				if(Buffs[j].Key == snap.Key)
				{
					existingIndex = j;
					break;
				}
			}

			if(existingIndex >= 0)
			{
				var item = Buffs[existingIndex];
				item.Apply(snap.Name, snap.ValueText, snap.Brush, snap.CardId);
				if(existingIndex != targetIndex)
					Buffs.Move(existingIndex, targetIndex);
			}
			else
			{
				Buffs.Insert(targetIndex, new BattlegroundsBuffItemViewModel(snap.Key, snap.Name, snap.ValueText, snap.Brush, snap.CardId));
			}
		}

		if(previousCount != Buffs.Count)
			NotifyCollectionStateChanged();
	}

	private void NotifyCollectionStateChanged()
	{
		OnPropertyChanged(nameof(EmptyVisibility));
		OnPropertyChanged(nameof(ItemsVisibility));
	}

	private List<BuffSnapshot> BuildSnapshots(GameV2 game, bool isZh)
	{
		var result = new List<BuffSnapshot>();
		var playerEntity = game.PlayerEntity;
		if(playerEntity == null)
			return result;

		var isDuos = game.IsBattlegroundsDuosMatch;
		var playerEnchantments = game.Entities.Values
			.Where(x => x.IsAttachedTo(playerEntity.Id) && (x.IsInPlay || x.IsInSetAside))
			.ToList();

		// 1. Tavern Spell stat bonus (酒馆法术)
		var permSpell = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.WearyMage_TavernSpellPlayerEnchantDnt);
		var (tempSpellAtk, tempSpellHp) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.TempTavernSpellPlayerEnchantDnt);
		var enchSpellAtk = (permSpell?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0) + tempSpellAtk;
		var enchSpellHp = (permSpell?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0) + tempSpellHp;
		var spellAtk = playerEntity.HasTag(GameTag.TAVERN_SPELL_ATTACK_INCREASE)
			? playerEntity.GetTag(GameTag.TAVERN_SPELL_ATTACK_INCREASE)
			: enchSpellAtk;
		var spellHp = playerEntity.HasTag(GameTag.TAVERN_SPELL_HEALTH_INCREASE)
			? playerEntity.GetTag(GameTag.TAVERN_SPELL_HEALTH_INCREASE)
			: enchSpellHp;
		if(spellAtk == 0)
			spellAtk = enchSpellAtk;
		if(spellHp == 0)
			spellHp = enchSpellHp;
		AddStatBuffIfNonZero(result, "tavern_spell", isZh ? "酒馆法术" : "Tavern Spells", spellAtk, spellHp, NonCollectible.Neutral.StaffOfEnrichment);

		// 2. Blood Gem stats (鲜血宝石, base +1/+1)
		var bloodGemEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.MoonBaconJazzer_BloodGemPlayerEnchantDnt);
		var gemAtkBonus = Math.Max(bloodGemEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0, playerEntity.GetTag(GameTag.BACON_BLOODGEMBUFFATKVALUE));
		var gemHpBonus = Math.Max(bloodGemEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0, playerEntity.GetTag(GameTag.BACON_BLOODGEMBUFFHEALTHVALUE));
		if(gemAtkBonus != 0 || gemHpBonus != 0)
		{
			var gemName = GetCardName(NonCollectible.Neutral.BloodGem1, isZh ? "鲜血宝石" : "Blood Gem");
			AddStatBuff(result, "blood_gem", gemName, 1 + gemAtkBonus, 1 + gemHpBonus, NonCollectible.Neutral.BloodGem1);
		}

		// 3. Beast global stat bonus (野兽属性: Goldrinn's Blessing permanent + Goldrinn / Fang Anklet / Hummingbird active)
		var goldrinnBlessing = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.TimewarpedGoldrinn_GoldrinnsBlessingPlayerEnchantDnt);
		var (goldrinnCombatAtk, goldrinnCombatHp) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.GoldrinntheGreatWolf_GoldrinnPlayerEnchantDnt);
		var (fangAnkletAtk, fangAnkletHp) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.FangAnklet_FangAnkletPlayerEnchantDnt);
		var (hummingBirdAtk, _) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.HummingBird_HummingBirdPlayerEnchantDnt);
		var beastAtk = (goldrinnBlessing?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0) + goldrinnCombatAtk + fangAnkletAtk + hummingBirdAtk;
		var beastHp = (goldrinnBlessing?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0) + goldrinnCombatHp + fangAnkletHp;
		AddStatBuffIfNonZero(result, "beast_bonus", isZh ? "野兽属性" : "Beast Bonus", beastAtk, beastHp, NonCollectible.Neutral.GoldrinnTheGreatWolf);

		// 4. Beetle Army (甲虫, base 2/2)
		var beetleEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.RunedProgenitor_BeetleArmyPlayerEnchantDnt);
		var beetleAtk = beetleEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		var beetleHp = beetleEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0;
		if(beetleAtk != 0 || beetleHp != 0)
		{
			var beetleName = GetCardName(NonCollectible.Neutral.BoonofBeetles_BeetleToken1, isZh ? "甲虫" : "Beetle");
			var text = $"{2 + beetleAtk}/{2 + beetleHp}";
			result.Add(new BuffSnapshot("beetle", beetleName, text, SelectStatBrush(beetleAtk, beetleHp), NonCollectible.Neutral.BoonofBeetles_BeetleToken1));
		}

		// 5. Undead bonus attack/health (亡灵属性)
		var undeadEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.NerubianDeathswarmer_UndeadBonusAttackPlayerEnchantDnt);
		var undeadAtk = undeadEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		var undeadHp = undeadEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0;
		AddStatBuffIfNonZero(result, "undead_bonus", isZh ? "亡灵属性" : "Undead Bonus", undeadAtk, undeadHp, NonCollectible.Neutral.NerubianDeathswarmer);

		// 6. Elemental extra buff amplification (元素加成)
		var elemExtraAtk = playerEntity.GetTag(GameTag.BACON_ELEMENTAL_BUFFATKVALUE);
		var elemExtraHp = playerEntity.GetTag(GameTag.BACON_ELEMENTAL_BUFFHEALTHVALUE);
		AddStatBuffIfNonZero(result, "elemental_extra", isZh ? "元素加成" : "Elemental Bonus", elemExtraAtk, elemExtraHp, NonCollectible.Neutral.Sellemental);

		// 7. Tavern Elemental shop buff (酒馆元素)
		var (tavernElemAtk, tavernElemHp) = SumPermanentEnchants(playerEnchantments, isDuos, ElementalShopBuffCardIds);
		AddStatBuffIfNonZero(result, "tavern_elemental", isZh ? "酒馆元素" : "Tavern Elementals", tavernElemAtk, tavernElemHp, NonCollectible.Neutral.NomiKitchenNightmare);

		// 8. Tavern Minion shop buff (酒馆随从 + tribe-specific shop buffs)
		var (tavernMinionAtk, tavernMinionHp) = SumPermanentEnchants(playerEnchantments, isDuos, TavernMinionShopBuffCardIds);
		AddStatBuffIfNonZero(result, "tavern_minion", isZh ? "酒馆随从" : "Tavern Minions", tavernMinionAtk, tavernMinionHp, NonCollectible.Neutral.Felemental);

		foreach(var tribeShop in TribeShopBuffDefinitions)
		{
			var ench = FirstPermanentEnchant(playerEnchantments, isDuos, tribeShop.EnchantCardId);
			var tAtk = ench?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
			var tHp = ench?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0;
			AddStatBuffIfNonZero(result, tribeShop.Key, isZh ? tribeShop.ZhLabel : tribeShop.EnLabel, tAtk, tHp, tribeShop.IconCardId);
		}

		// 9. Whelp buff (雏龙属性)
		var whelpEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.BurgeoningWhelp_WhelpBuffPlayerEnchantDnt);
		var whelpAtk = whelpEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		var whelpHp = whelpEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0;
		AddStatBuffIfNonZero(result, "whelp_bonus", isZh ? "雏龙属性" : "Whelp Bonus", whelpAtk, whelpHp, NonCollectible.Neutral.TwilightHatchling_TwilightWhelpToken);

		// 10. Volumizer magnetic buff (扩音机磁力)
		var volumizerEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.AutoAccelerator_VolumizerPlayerEnchantDnt);
		var volAtk = Math.Max(playerEntity.GetTag(BaconVolumizerAttackBuffTag), volumizerEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0);
		var volHp = Math.Max(playerEntity.GetTag(BaconVolumizerHealthBuffTag), volumizerEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0);
		AddStatBuffIfNonZero(result, "volumizer", isZh ? "扩音机磁力" : "Volumizers", volAtk, volHp, NonCollectible.Neutral.AutoAccelerator);

		// 11. Pirate & Mech global/combat buffs (海盗属性 / 机械属性)
		var (cruiseAtk, _) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.CruiseController_CruiseControllerPlayerEnchantEnchantment);
		var pirateAtk = playerEntity.GetTag(GameTag.BACON_PIRATE_BUFFATKVALUE) + cruiseAtk;
		var pirateHp = playerEntity.GetTag(GameTag.BACON_PIRATE_BUFFHEALTHVALUE);
		AddStatBuffIfNonZero(result, "pirate_bonus", isZh ? "海盗属性" : "Pirate Bonus", pirateAtk, pirateHp, NonCollectible.Neutral.FreedealingGambler);

		var (inventorMechAtk, inventorMechHp) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.IngeniousInventor_IngeniousInventorPlayerEnchant);
		AddStatBuffIfNonZero(result, "mech_bonus", isZh ? "机械属性" : "Mech Bonus", inventorMechAtk, inventorMechHp, NonCollectible.Neutral.IngeniousInventor);

		// 12. Player Deity stats (神明)
		var deitySigil = game.Entities.Values
			.Where(x => x.CardId == NonCollectible.Neutral.SecretDeityDnt
				&& x.IsControlledBy(game.Player.Id)
				&& !x.IsInZone(Zone.REMOVEDFROMGAME))
			.OrderByDescending(x => x.Id)
			.FirstOrDefault();
		var deityAtk = deitySigil?.GetTag(GameTag.BACON_EVOLUTION_CARD_OVERWRITE_ATK) ?? 0;
		var deityHp = deitySigil?.GetTag(GameTag.BACON_EVOLUTION_CARD_OVERWRITE_HEALTH) ?? 0;
		if(deitySigil == null && !isDuos)
		{
			deityAtk = playerEntity.GetTag(GameTag.BACON_OLD_GOD_ATTACK);
			deityHp = playerEntity.GetTag(GameTag.BACON_OLD_GOD_HEALTH);
		}
		if(deityAtk > 1 || deityHp > 1)
		{
			var deityDbfId = deitySigil?.GetTag(GameTag.BACON_EVOLUTION_CARD_ID) ?? 0;
			var deityCard = (deityDbfId > 0 ? Database.GetCardFromDbfId(deityDbfId, false) : null) ?? game.BattlegroundsPlayerDeity;
			if(deityCard != null)
			{
				var deityName = !string.IsNullOrEmpty(deityCard.LocalizedName) ? deityCard.LocalizedName! : (isZh ? "神明" : "Deity");
				result.Add(new BuffSnapshot("deity", deityName, $"{deityAtk}/{deityHp}", BattlegroundsBuffItemViewModel.PositiveStatBrush, deityCard.Id));
			}
		}

		// 13. Unit-specific global scaling
		// Eternal Knight (+4/+2 per stack)
		var knightEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.EternalKnight_EternalKnightPlayerEnchantDnt);
		var portraitEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.EternalPortrait_GreaterEternalPortraitPlayerEnchDnt);
		var eternalKnightCount = knightEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		var eternalLegionCount = knightEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_3) ?? 0;
		if(eternalLegionCount == 0)
			eternalLegionCount = portraitEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		var knightStacks = eternalKnightCount + eternalLegionCount;
		if(knightStacks > 0)
		{
			var name = GetCardName(NonCollectible.Neutral.EternalKnight, isZh ? "永恒骑士" : "Eternal Knight");
			AddStatBuff(result, "eternal_knight", name, knightStacks * 4, knightStacks * 2, NonCollectible.Neutral.EternalKnight);
		}

		// Ancestral Automaton (+3/+2 per stack)
		var automatonEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.AncestralAutomaton_AncestralAutomatonPlayerEnchantDnt);
		var automatonStacks = automatonEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		if(automatonStacks > 0)
		{
			var name = GetCardName(NonCollectible.Neutral.AncestralAutomaton, isZh ? "星元自动机" : "Automaton");
			AddStatBuff(result, "automaton", name, automatonStacks * 3, automatonStacks * 2, NonCollectible.Neutral.AncestralAutomaton);
		}

		// San'layn Scribe (+4/+4 per stack)
		var scribeEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.SanlaynScribe_SanlaynScribePlayerEnchantDnt);
		var scribeStacks = scribeEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		if(scribeStacks > 0)
		{
			var name = GetCardName(NonCollectible.Neutral.SanlaynScribe, isZh ? "萨莱茵铭文师" : "San'layn Scribe");
			AddStatBuff(result, "sanlayn_scribe", name, scribeStacks * 4, scribeStacks * 4, NonCollectible.Neutral.SanlaynScribe);
		}

		// Growing Ooze (base +2/+1, +2/+1 per stack)
		var oozeEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.GrowingOoze_GrowingOozePlayerEnchantDnt);
		var oozeStacks = oozeEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		if(oozeStacks > 0)
		{
			var name = GetCardName(NonCollectible.Neutral.GrowingOozeBATTLEGROUNDS, isZh ? "成长软泥怪" : "Growing Ooze");
			AddStatBuff(result, "growing_ooze", name, 2 + oozeStacks * 2, 1 + oozeStacks, NonCollectible.Neutral.GrowingOozeBATTLEGROUNDS);
		}

		// Haunted Carapace (active turn/combat aura)
		var (carapaceAtk, carapaceHp) = SumInPlayEnchants(playerEnchantments, NonCollectible.Neutral.HauntedCarapace_HauntedCarapacePlayerEnchantDnt);
		if(carapaceAtk != 0 || carapaceHp != 0)
		{
			var name = GetCardName(NonCollectible.Neutral.HauntedCarapace, isZh ? "闹鬼甲壳" : "Haunted Carapace");
			AddStatBuff(result, "haunted_carapace", name, carapaceAtk, carapaceHp, NonCollectible.Neutral.HauntedCarapace);
		}

		// Deep Blues (base +2/+2 + permanent bonus)
		var deepBlueEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.DeepBlueCrooner_DeepBlueCroonerPlayerEnchantDnt);
		var deepBlueAtkBonus = deepBlueEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		var deepBlueHpBonus = deepBlueEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0;
		if(deepBlueAtkBonus > 0 || deepBlueHpBonus > 0)
		{
			var effectiveHpBonus = deepBlueHpBonus > 0 ? deepBlueHpBonus : deepBlueAtkBonus;
			var name = GetCardName(NonCollectible.Neutral.DeepBlueCrooner_DeepBluesToken, isZh ? "深沉蓝调" : "Deep Blues");
			AddStatBuff(result, "deep_blues", name, 2 + deepBlueAtkBonus, 2 + effectiveHpBonus, NonCollectible.Neutral.DeepBlueCrooner);
		}

		// Ballers (base +1 + sold count)
		var ballerEnchant = FirstPermanentEnchant(playerEnchantments, isDuos, NonCollectible.Neutral.FireBaller_BallerPlayerEnchantDnt);
		var ballerStacks = ballerEnchant?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0;
		if(ballerStacks > 0)
		{
			var name = GetCardName(NonCollectible.Neutral.FireBaller, isZh ? "火焰投球手" : "Baller");
			result.Add(new BuffSnapshot("baller", name, $"+{1 + ballerStacks}", BattlegroundsBuffItemViewModel.PositiveStatBrush, NonCollectible.Neutral.FireBaller));
		}

		// 14. Global economy modifiers
		var maxGold = Math.Max(game.Player.MaxGold, playerEntity.GetTag(BaconMaxGoldTag));
		if(maxGold > 10)
		{
			result.Add(new BuffSnapshot("max_gold", isZh ? "铸币上限" : "Max Gold", maxGold.ToString(), BattlegroundsBuffItemViewModel.ResourceGoldBrush, NonCollectible.Neutral.TavernCoin));
		}

		var extraGoldNextTurn = playerEntity.GetTag(GameTag.BACON_PLAYER_EXTRA_GOLD_NEXT_TURN);
		if(extraGoldNextTurn > 0)
		{
			result.Add(new BuffSnapshot("extra_gold", isZh ? "下回合铸币" : "Gold Next Turn", $"+{extraGoldNextTurn}", BattlegroundsBuffItemViewModel.ResourceGoldBrush, NonCollectible.Neutral.TavernCoin));
		}

		var freeRefreshes = playerEntity.GetTag(GameTag.BACON_FREE_REFRESH_COUNT);
		if(freeRefreshes > 0)
		{
			result.Add(new BuffSnapshot("free_refresh", isZh ? "免费刷新" : "Free Refreshes", freeRefreshes.ToString(), BattlegroundsBuffItemViewModel.ResourceGoldBrush, NonCollectible.Neutral.RefreshingAnomaly));
		}

		// Some rows combine permanent stats with a turn/combat effect. Only save
		// the permanent part for the next reconnect, never the displayed total.
		foreach(var row in result)
		{
			if(row.Key is not ("beast_bonus" or "pirate_bonus" or "tavern_spell"))
				History.Observe(row.Key, row);
		}

		void RememberStats(string key, int attack, int health, bool bothTagsPresent)
		{
			if(attack == 0 && health == 0)
			{
				if(bothTagsPresent)
					History.Remove(key);
				return;
			}
			var index = result.FindIndex(x => x.Key == key);
			if(index >= 0)
			{
				var row = result[index];
				History.Observe(key, new BuffSnapshot(key, row.Name, FormatSignedStats(attack, health), SelectStatBrush(attack, health), row.CardId));
			}
		}

		bool HasBoth(GameTag attack, GameTag health) => playerEntity.Tags.ContainsKey(attack) && playerEntity.Tags.ContainsKey(health);
		bool HasStats(Entity? enchant) => enchant != null && enchant.Tags.ContainsKey(GameTag.TAG_SCRIPT_DATA_NUM_1)
			&& enchant.Tags.ContainsKey(GameTag.TAG_SCRIPT_DATA_NUM_2);
		var hasTempSpell = tempSpellAtk != 0 || tempSpellHp != 0;
		RememberStats("tavern_spell",
			hasTempSpell ? permSpell?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0 : spellAtk,
			hasTempSpell ? permSpell?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0 : spellHp,
			HasStats(permSpell) || !hasTempSpell && HasBoth(GameTag.TAVERN_SPELL_ATTACK_INCREASE, GameTag.TAVERN_SPELL_HEALTH_INCREASE));
		RememberStats("beast_bonus", goldrinnBlessing?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) ?? 0,
			goldrinnBlessing?.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) ?? 0, HasStats(goldrinnBlessing));
		RememberStats("pirate_bonus", pirateAtk - cruiseAtk, pirateHp,
			HasBoth(GameTag.BACON_PIRATE_BUFFATKVALUE, GameTag.BACON_PIRATE_BUFFHEALTHVALUE));

		// A confirmed zero is an update too. Missing tags during CREATE_GAME are not.
		if(gemAtkBonus == 0 && gemHpBonus == 0 && (HasStats(bloodGemEnchant)
			|| HasBoth(GameTag.BACON_BLOODGEMBUFFATKVALUE, GameTag.BACON_BLOODGEMBUFFHEALTHVALUE)))
			History.Remove("blood_gem");
		if(elemExtraAtk == 0 && elemExtraHp == 0 && HasBoth(GameTag.BACON_ELEMENTAL_BUFFATKVALUE, GameTag.BACON_ELEMENTAL_BUFFHEALTHVALUE))
			History.Remove("elemental_extra");
		if(volAtk == 0 && volHp == 0 && (HasStats(volumizerEnchant) || HasBoth(BaconVolumizerAttackBuffTag, BaconVolumizerHealthBuffTag)))
			History.Remove("volumizer");
		if(maxGold <= 10 && playerEntity.Tags.ContainsKey(BaconMaxGoldTag))
			History.Remove("max_gold");

		return result;
	}

	private static Entity? FirstPermanentEnchant(List<Entity> playerEnchantments, bool isDuos, string cardId)
	{
		return playerEnchantments
			.Where(x => x.CardId == cardId && (isDuos ? x.IsInPlay : (x.IsInPlay || x.IsInSetAside)))
			.OrderByDescending(x => x.IsInPlay)
			.ThenByDescending(x => x.Id)
			.FirstOrDefault();
	}

	private static (int Atk, int Hp) SumPermanentEnchants(List<Entity> playerEnchantments, bool isDuos, IEnumerable<string> cardIds)
	{
		var atk = 0;
		var hp = 0;
		foreach(var cardId in cardIds)
		{
			var ench = FirstPermanentEnchant(playerEnchantments, isDuos, cardId);
			if(ench != null)
			{
				atk += ench.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1);
				hp += ench.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2);
			}
		}
		return (atk, hp);
	}

	private static (int Atk, int Hp) SumInPlayEnchants(List<Entity> playerEnchantments, string cardId)
	{
		var atk = 0;
		var hp = 0;
		foreach(var ench in playerEnchantments)
		{
			if(ench.IsInPlay && ench.CardId == cardId)
			{
				atk += ench.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1);
				hp += ench.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2);
			}
		}
		return (atk, hp);
	}

	private static void AddStatBuffIfNonZero(List<BuffSnapshot> list, string key, string name, int atk, int hp, string? cardId)
	{
		if(atk == 0 && hp == 0)
			return;
		AddStatBuff(list, key, name, atk, hp, cardId);
	}

	private static void AddStatBuff(List<BuffSnapshot> list, string key, string name, int atk, int hp, string? cardId)
	{
		list.Add(new BuffSnapshot(key, name, FormatSignedStats(atk, hp), SelectStatBrush(atk, hp), cardId));
	}

	private static SolidColorBrush SelectStatBrush(int atk, int hp)
		=> (atk < 0 || hp < 0) ? BattlegroundsBuffItemViewModel.NegativeStatBrush : BattlegroundsBuffItemViewModel.PositiveStatBrush;

	private static string FormatSignedStats(int atk, int hp)
		=> $"{FormatSignedValue(atk)}/{FormatSignedValue(hp)}";

	private static string FormatSignedValue(int value)
		=> value >= 0 ? $"+{value}" : value.ToString();

	private static string GetCardName(string cardId, string fallback)
	{
		var name = Database.GetCardFromId(cardId)?.LocalizedName;
		return !string.IsNullOrWhiteSpace(name) ? name! : fallback;
	}

	internal readonly struct BuffSnapshot
	{
		public BuffSnapshot(string key, string name, string valueText, SolidColorBrush brush, string? cardId)
		{
			Key = key;
			Name = name;
			ValueText = valueText;
			Brush = brush;
			CardId = cardId;
		}

		public string Key { get; }
		public string Name { get; }
		public string ValueText { get; }
		public SolidColorBrush Brush { get; }
		public string? CardId { get; }
	}
}
