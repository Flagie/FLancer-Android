// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Linq;
using ImGuiNET;
using LibreLancer.Client;
using LibreLancer.Client.Components;
using LibreLancer.Data;
using LibreLancer.Data.GameData.World;
using LibreLancer.Utf.Dfm;
using LibreLancer.Data.Schema.MBases;
using LibreLancer.Data.Schema.Missions;
using LibreLancer.Data.Schema.Solar;
using LibreLancer.Graphics.Text;
using LibreLancer.ImUI.NodeEditor;
using LibreLancer.Infocards;
using LibreLancer.Input;
using LibreLancer.Interface;
using LibreLancer.Net;
using LibreLancer.Net.Protocol;
using LibreLancer.Render;
using LibreLancer.Resources;
using LibreLancer.Thn;
using LibreLancer.World;
using LibreLancer.World.Components;

namespace LibreLancer
{
    public class RoomGameplay : GameState, IGameplayEventHandler
    {
        private static readonly string[] TOP_IDS =
        [ // IDS that goes up the top?
            "IDS_HOTSPOT_DECK",
            "IDS_HOTSPOT_EQUIPMENTDEALER_ROOM",
            "IDS_HOTSPOT_SHIPDEALER_ROOM",
            "IDS_HOTSPOT_COMMODITYTRADER_ROOM",
            "IDS_HOTSPOT_BAR",
            "IDS_HOTSPOT_EXIT",
            "IDS_HOTSPOT_PLANETSCAPE"
        ];

        private const string LAUNCH_ACTION = "$LAUNCH";
        private const string INVALID_ACTION = "$INVALID";
        private const string JOB_BOARD_ACTION = "$JOB_BOARD";
        private Base currentBase;
        private StarSystem starSystem;
        private BaseRoom currentRoom;
        private Cutscene? scene;
        private UiContext ui;
        private Action<NetBaseNpcDialog>? baseNpcDialogHandler;
        private GameObject? debugSelected;

        private CGameSession session;
        private string baseId;
        private string? active;
        private Cursor cursor;
        private Cursor talk_story;
        private readonly Dictionary<string, Cursor> npcCursors =
            new(StringComparer.OrdinalIgnoreCase);
        private string? virtualRoom;
        private List<BaseHotspot> tophotspots;
        private ThnScript[] sceneScripts = [];
        private ThnScript? waitingForFinish;
        private StoryCutsceneIni? currentCutscene;
        private ScriptState currentState = ScriptState.None;
        private Infocard roomInfocard;
        private BaseUiApi uiApi;
        private bool paused = false;
        private int nextObjectiveUpdate = 0;

        private const int OBJECTIVE_WAIT_TIME = 16;
        private int waitObjectiveFrames = 16;
        private bool firstFrame = false; // Stops a desync in scene starting
        private double letterboxAmount = 1;
        private bool animatingLetterbox = false;
        private List<RTCHotspot> hotspots = [];
        private GameObject playerShip = null!;
        private HashSet<string> processedPaths = [];
        private Queue<StoryCutsceneIni> toPlay = new();
        private readonly Dictionary<string, string> baseNpcSpots = new(StringComparer.OrdinalIgnoreCase);
        private bool didLaunch = false;
        private readonly bool isPlanet;
        private bool hasLandingAnimation;
        private double locationAnnouncementDelay = -1;
        private readonly Dictionary<string, ThnSceneObject> baseNpcObjects =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, BaseNpc> baseNpcData =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, BaseNpcRumor?> baseNpcRumors =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, BaseNpcBribe> baseNpcBribes =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> consumedBaseNpcInteractions =
            new(StringComparer.OrdinalIgnoreCase);

        private enum ScriptState
        {
            None,
            Cutscene,
            Enter,
            Launch
        }

        public RoomGameplay(FreelancerGame g, CGameSession session, string newBase, BaseRoom? room = null,
            string? virtualRoom = null) : base(g)
        {
            // Load room data
            this.session = session;
            baseId = newBase;
            currentBase = g.GameData.Items.Bases.Get(newBase) ??
                          throw new DataException($"Could not find base: {newBase}");
            currentRoom = room ?? currentBase.StartRoom;

            var roomNickname = virtualRoom ?? currentRoom.Nickname;
            this.virtualRoom = virtualRoom;

            starSystem = g.GameData.Items.Systems.Get(currentBase.System) ??
                         throw new DataException($"Could not find system: {currentBase.System}");
            var systemObject = starSystem.Objects.FirstOrDefault((o) => o.Base == currentBase);
            isPlanet = systemObject?.Archetype?.Type == ArchetypeType.planet;

            // Find infocard
            var ids = systemObject?.IdsInfo ?? 0;
            roomInfocard = g.GameData.GetInfocard(ids);

            if (g.GameData.GetRelatedInfocard(ids, out var ic2))
            {
                roomInfocard.Nodes.Add(new InfocardParagraphNode());
                roomInfocard.Nodes.AddRange(ic2.Nodes);
            }

            // Create user interface
            tophotspots = [];

            foreach (var hp in currentRoom.Hotspots.Where(hp => TOP_IDS.Contains(hp.Name)))
            {
                tophotspots.Add(hp);
            }

            SetActiveHotspot(roomNickname);
            Game.Keyboard.TextInput += Game_TextInput;
            Game.Keyboard.KeyDown += Keyboard_KeyDown;
            Game.Mouse.MouseDown += MouseOnMouseDown;
            Game.GameData.PopulateCursors();
            cursor = Game.ResourceManager.GetCursor("arrow")!;
            talk_story = Game.ResourceManager.GetCursor("talk_story")!;
            foreach (var name in new[]
                     {
                         "talk_blowoff",
                         "talk_mission",
                         "talk_bribe",
                         "talk_info",
                         "talk_rumor",
                         "talk_equip_dealer",
                         "talk_commodity_dealer",
                         "talk_ship_dealer"
                     })
            {
                var interactionCursor = Game.ResourceManager.GetCursor(name);
                if (interactionCursor != null)
                    npcCursors[name] = interactionCursor;
            }
            ui = Game.Ui;
            nextObjectiveUpdate = session.CurrentObjective.Ids;
            session.ObjectiveUpdated = () => nextObjectiveUpdate = session.CurrentObjective.Ids;
            ui.GameApi = uiApi = new BaseUiApi(this);
            ui.OpenScene("baseside");

            baseNpcDialogHandler = dialog => ui.Event("BaseNpcDialog", dialog);
            session.OnBaseNpcDialog = baseNpcDialogHandler;

            // Setup thorn scene
            SwitchToRoom(room == null && session.PlayerShip != null);
            FadeIn(0.8, 1.7);
            GC.Collect();
        }

        public override void OnSettingsChanged()
        {
            scene?.Renderer?.Settings = Game.Config.Settings;
        }

        protected override void OnActionDown(InputAction action)
        {
            if (ui.KeyboardGrabbed)
            {
                return;
            }

            switch (action)
            {
                case InputAction.USER_CHAT:
                    ui.ChatboxEvent();
                    break;
            }
        }

        private void MouseOnMouseDown(MouseEventArgs e)
        {
            if (ui.HasModal || ui.MouseWanted(e.X, e.Y))
                return;

            RTCHotspot? hp = GetHotspot(e.X, e.Y);

            if (hp != null)
            {
                PlayScript(hp.ini, CutsceneState.Regular);
                session.RpcServer.StoryNPCSelect(hp.npc, currentRoom.Nickname, currentBase.Nickname);
                return;
            }

            var npc = GetBaseNpcHotspot(e.X, e.Y);
            if (npc == null)
                return;

            if (consumedBaseNpcInteractions.Contains(npc.Nickname))
                return;

            FLLog.Info("NPC", $"NPC clicked: base={currentBase.Nickname}, room={currentRoom.Nickname}, virtual={virtualRoom ?? "NONE"}, npc={npc.Nickname}");

            var action = BaseNpcPopulation.GetServiceAction(npc);
            if (action != null)
            {
                ui.Event("OpenBaseAction", action);
            }
            else
            {
                OpenBaseNpcDialog(npc);
            }
        }

        private void OpenBaseNpcDialog(BaseNpc npc)
        {
            var options = new List<NetBaseNpcOption>();

            baseNpcBribes.TryGetValue(npc.Nickname, out var bribe);
            baseNpcRumors.TryGetValue(npc.Nickname, out var rumor);
            if (!BaseNpcRules.CanHearRumors(npc.Affiliation, session.PlayerReputations))
                rumor = null;
            var reputation = session.PlayerReputations.GetReputation(npc.Affiliation);
            var interaction = BaseNpcPopulation.GetInteractionCursor(
                npc,
                session.MissionOffers.Length > 0,
                rumor,
                bribe,
                reputation);

            if (interaction == "talk_bribe" && bribe != null)
            {
                options.Add(NetBaseNpcOption.ForBribe(npc.Bribes.IndexOf(bribe), bribe));
            }
            else if (interaction == "talk_rumor" && rumor != null)
            {
                options.Add(new NetBaseNpcOption
                {
                    Id = BaseNpcOptionId.Encode(
                        npc.Rumors.IndexOf(rumor),
                        BaseNpcOptionType.Rumor),
                    Kind = BaseNpcOptionKind.Rumor,
                    Text = rumor.Ids,
                    Contents = rumor.Ids
                });
            }
            else if (interaction == "talk_info")
            {
                for (var i = 0; i < npc.Know.Count; i++)
                {
                    var know = npc.Know[i];
                    if (know.Ids1 == 0 || know.Ids2 == 0 ||
                        reputation < know.RepThreshold)
                        continue;
                    options.Add(new NetBaseNpcOption
                    {
                        Id = BaseNpcOptionId.Encode(i, BaseNpcOptionType.Knowledge),
                        Kind = BaseNpcOptionKind.Knowledge,
                        Text = know.Ids1,
                        Contents = know.Ids2,
                        Price = know.Price,
                        ObjectNames = GetKnowledgeObjectNames(know)
                    });
                }
            }

            if (interaction == "talk_mission" && npc.Mission != null && session.MissionOffers.Length > 0)
            {
                options.Add(new NetBaseNpcOption
                {
                    Id = 0,
                    Kind = BaseNpcOptionKind.Mission,
                    Text = 1350
                });
            }

            var dialog = new NetBaseNpcDialog
            {
                Npc = npc.Nickname,
                IndividualName = npc.IndividualName,
                Contents = interaction == "talk_rumor" ? rumor?.Ids ?? 0 : 0,
                Options = options.ToArray()
            };

            session.BaseNpcDialog = dialog;
            FLLog.Info("NPC", $"Opening local NPC dialog: npc={npc.Nickname}, interaction={interaction}, rumor={dialog.Contents}, bribe={(bribe != null ? bribe.Ids : 0)}, knowledge={dialog.Options.Count(x => x.Kind == BaseNpcOptionKind.Knowledge)}, options={dialog.Options.Length}");
            ui.Event("BaseNpcDialog", dialog);
        }

        private string[] GetKnowledgeObjectNames(NpcKnow know)
        {
            var names = new List<string>();
            foreach (var objectNickname in know.Objects)
            {
                var systemObject = Game.GameData.Items.Systems
                    .SelectMany(system => system.Objects)
                    .FirstOrDefault(obj => obj.Nickname.Equals(
                        objectNickname,
                        StringComparison.OrdinalIgnoreCase));
                var objectName = systemObject == null
                    ? ""
                    : Game.GameData.GetString(systemObject.IdsName);
                names.Add(string.IsNullOrWhiteSpace(objectName)
                    ? objectNickname
                    : objectName);
            }

            return names.ToArray();
        }

        private void MissionAccepted()
        {
            session.RpcServer.RTCMissionAccepted();
            PlayScript(currentCutscene!, CutsceneState.Accept);
        }

        private void MissionRejected()
        {
            session.RpcServer.RTCMissionRejected();
            PlayScript(currentCutscene!, CutsceneState.Reject);
        }

        private void SetActiveHotspot(string rm)
        {
            foreach (var hp in tophotspots.Where(hp => hp.SetVirtualRoom == rm))
            {
                active = hp.Name;
                return;
            }

            foreach (var hp in tophotspots.Where(hp => hp.Room == rm))
            {
                active = hp.Name;
                return;
            }
        }

        [WattleScript.Interpreter.WattleScriptUserData]
        public class BaseUiApi : UiApi
        {
            private RoomGameplay g;
            private readonly NewsArticle[] articles;

            public BaseUiApi(RoomGameplay g)
            {
                this.g = g;
                articles = g.session.News;
                Trader = new Trader(g.session);
                ShipDealer = new ShipDealer(g.session);
            }

            public int CurrentRank => g.session.CurrentRank;
            public double NetWorth => (double) g.session.NetWorth;
            public double NextLevelWorth => (double) g.session.NextLevelWorth;
            public PlayerStats Statistics => g.session.Statistics;

            public double CharacterPlayTime => g.session.CharacterPlayTime;
            public bool HasShip() => g.session.PlayerShip != null;

            public GameSettings GetCurrentSettings() => g.Game.Config.Settings.MakeCopy();

            public int GetObjectiveStrid() => g.session.CurrentObjective.Ids;

            public DisplayFaction[] GetPlayerRelations() => g.session.GetUIRelations();

            public KeyMapTable GetKeyMap()
            {
                var table = new KeyMapTable(g.Game.InputMap, g.Game.GameData.Items.Ini.Infocards);
                table.OnCaptureInput += (k) => { g.Input.KeyCapture = k; };
                return table;
            }

            public void ApplySettings(GameSettings settings)
            {
                g.Game.Config.Settings.Apply(settings);
                g.Game.Config.Save();
            }

            public void MissionResponse(string r)
            {
                if (r == "accept")
                {
                    g.MissionAccepted();
                }
                else
                {
                    g.MissionRejected();
                }
            }

            public SaveGameFolder SaveGames() => g.Game.Saves;
            public void DeleteSelectedGame() => g.Game.Saves.TryDelete(g.Game.Saves.Selected);

            public void LoadSelectedGame()
            {
                g.FadeOut(0.2, () =>
                {
                    g.session.OnExit();
                    var embeddedServer =
                        new EmbeddedServer(g.Game.GameData, g.Game.ResourceManager, g.Game.GetSaveFolder());
                    var session = new CGameSession(g.Game, embeddedServer);
                    embeddedServer.StartFromSave(g.Game.Saves.SelectedFile!,
                        File.ReadAllBytes(g.Game.Saves.SelectedFile!));
                    g.Game.ChangeState(new NetWaitState(session, g.Game));
                });
            }

            public void PopupFinish(string id)
            {
                g.waitObjectiveFrames = 30;
                g.session.RpcServer.ClosedPopup(id);
            }

            public void SaveGame(string description)
            {
                g.session.Save(description);
            }

            public void Resume()
            {
                g.paused = false;
            }

            public void QuitToMenu()
            {
                g.session.QuitToMenu();
            }

            public NewsArticle[] GetNewsArticles() => articles;
            public NetMissionOffer[] GetMissionOffers() => g.session.MissionOffers;
            public void AcceptMissionOffer(int id)
            {
                g.session.RpcServer.AcceptMissionOffer(id);
            }
            public void BaseNpcOption(int optionId)
            {
                var npc = g.session.BaseNpcDialog?.Npc;
                if (string.IsNullOrEmpty(npc))
                    return;
                var dialog = g.session.BaseNpcDialog;
                var option = dialog?.Options.FirstOrDefault(x => x.Id == optionId);
                FLLog.Info("NPC", $"NPC option accepted: npc={npc}, option={optionId}, kind={option?.Kind ?? 0}, contents={dialog?.Contents ?? 0}");
                if (option?.Kind is BaseNpcOptionKind.Bribe or BaseNpcOptionKind.Knowledge)
                {
                    if (g.session.Credits >= option.Price)
                        g.consumedBaseNpcInteractions.Add(npc);
                    g.session.RpcServer.BaseNpcAccept(
                        g.currentBase.Nickname,
                        g.virtualRoom ?? g.currentRoom.Nickname,
                        npc,
                        optionId);
                }
                else if (dialog?.Contents != 0)
                {
                    g.session.RpcServer.BaseNpcAccept(
                        g.currentBase.Nickname,
                        g.virtualRoom ?? g.currentRoom.Nickname,
                        npc,
                        optionId);
                }
                else
                {
                    g.session.RpcServer.BaseNpcInteract(
                        g.currentBase.Nickname,
                        g.virtualRoom ?? g.currentRoom.Nickname,
                        npc,
                        optionId);
                }
            }
            public void OpenBaseAction(string action) => g.ui.Event("OpenBaseAction", action);
            public bool IsMultiplayer() => g.session.Multiplayer;
            public void HotspotPressed(string item) => g.Hud_OnManeuverSelected(item);
            public string ActiveNavbarButton() => g.active ?? "";

            public Infocard CurrentInfocard() => g.roomInfocard;

            public string FormatBaseNpcBribe(int ids, int factionIdsName, int price)
            {
                var format = g.Game.GameData.GetString(ids);
                var items = new List<IdsFormatItem>
                {
                    new('F', 0, factionIdsName),
                    new('d', 0, price.ToString())
                };

                var faction = g.Game.GameData.Items.Factions
                    .FirstOrDefault(x => x.IdsName == factionIdsName);
                if (faction != null)
                {
                    var index = 1;
                    foreach (var empathy in faction.FactionEmpathy)
                    {
                        if (empathy.Multiplier >= 0 || empathy.Other?.IdsName is not > 0)
                            continue;
                        items.Add(new IdsFormatItem('F', index++, empathy.Other.IdsName));
                    }
                }

                return IdsFormatting.Format(
                    format,
                    g.Game.GameData.Items.Ini.Infocards,
                    items.ToArray());
            }

            public string FormatBaseNpcKnowledge(int ids, string[] objectNames, int price)
            {
                var format = g.Game.GameData.GetString(ids);
                var items = new List<IdsFormatItem>();
                for (var i = 0; i < objectNames.Length; i++)
                    items.Add(new IdsFormatItem('s', i, objectNames[i]));
                items.Add(new IdsFormatItem('d', 0, price.ToString()));

                var result = IdsFormatting.Format(
                    format,
                    g.Game.GameData.Items.Ini.Infocards,
                    items.ToArray());


                if (!format.Contains("%d", StringComparison.Ordinal))
                    result = $"{result.TrimEnd()} for {price:N0} credits.";

                return result;
            }

            public string? CurrentInfoString() => null;

            public double GetCredits() => g.session.Credits;

            public UIInventoryItem[] GetPlayerInventory(string filter) => g.session.GetPlayerInventory(filter);
            public Infocard?[]? GetEquipmentStats(UIInventoryItem item) => Trader.GetEquipmentStats(item);

            public float GetCargoHoldSize() => g.session.GetCargoHoldSize();
            public float GetUsedCargoHoldSpace() => g.session.GetUsedCargoHoldSpace();
            public Infocard? GetPlayerShipInfocard() => g.session.GetPlayerShipInfocard();

            public Trader Trader;
            public ShipDealer ShipDealer;

            public ChatSource GetChats() => g.session.Chats;

            public void PopulateNavmap(Navmap navmap)
            {
                navmap.SetUniverse(g.Game.GameData.Items);
                navmap.SetVisitFunction(g.session.IsVisited);
                navmap.SetFactionRelationFunction(factionName =>
                {
                    var faction = g.Game.GameData.Items.Factions.Get(factionName);
                    return g.session.PlayerReputations.GetReputation(faction);
                });
                navmap.PopulateIcons(g.ui, g.starSystem);
                navmap.SetAddWaypointFunction(null);
                navmap.SetBestPathFunction((destinationSystem, destinationPosition) =>
                {
                    return g.session.ComputeBestPathToSelection(
                        g.starSystem,
                        g.session.PlayerPosition,
                        destinationSystem,
                        destinationPosition,
                        300f);
                });
                var dockedObject = g.starSystem.Objects.FirstOrDefault(x => x.Base == g.currentBase);
                navmap.SetPlayerPositionProvider(() => dockedObject?.Position ?? g.session.PlayerPosition);
                navmap.SetPlayerOrientationProvider(() => Quaternion.Identity);
                navmap.SetPlayerSystemProvider(() => g.starSystem.CRC);
                navmap.SetUserWaypointProvider(g.session.GetUserWaypointsForNavmap);
            }

            public KnownNavmapBaseList GetKnownNavmapBases() =>
                KnownNavmapBaseListBuilder.Build(g.Game.GameData, g.session);

            public int UserWaypointCount() => g.session.UserWaypointCount;

            public string UserWaypointPanelText(int index) => g.session.GetUserWaypointPanelText(index);

            public bool HasActiveRandomMission() => g.session.HasActiveRandomMission;

            public string ActiveRandomMissionDescription() =>
                g.session.ActiveRandomMissionDescription ?? "";

            public Infocard?[]? GetShipInfocards(bool playerShip)
            {
                if (playerShip)
                    return g.session.GetShipInfocards(g.session.PlayerShip);
                return [];
            }

            public void ClearUserWaypoints()
            {
                g.session.ClearUserWaypoints();
            }

            private bool IsVisited(uint hash)
            {
                if (!g.session.Visits.TryGetValue(hash, out var visit))
                {
                    return false;
                }

                return (visit & VisitFlags.Hidden) != VisitFlags.Hidden &&
                       (visit & VisitFlags.Visited) == VisitFlags.Visited;
            }

            public NavbarButtonInfo[] GetNavbarButtons()
            {
                var buttons = new NavbarButtonInfo[g.tophotspots.Count];

                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i] = new NavbarButtonInfo(
                        g.tophotspots[i].Name,
                        g.tophotspots[i].SetVirtualRoom ?? g.tophotspots[i].Room!
                    );
                }

                return buttons;
            }

            public NavbarButtonInfo[] GetActionButtons()
            {
                var actions = new List<NavbarButtonInfo>();
                string cRoom = (string.IsNullOrEmpty(g.virtualRoom) ? g.currentRoom.Nickname : g.virtualRoom)
                    .ToLowerInvariant();

                switch (cRoom)
                {
                    case "cityscape":
                    case "deck":
                    case "planetscape":
                        if (g.session.PlayerShip != null)
                        {
                            actions.Add(new NavbarButtonInfo(LAUNCH_ACTION, "IDS_HOTSPOT_LAUNCH"));
                        }

                        break;
                    case "bar":
                        if (g.session.MissionOffers.Length > 0)
                        {
                            actions.Add(new NavbarButtonInfo(JOB_BOARD_ACTION, "IDS_HOTSPOT_MISSIONVENDOR"));
                        }
                        if (g.session.News?.Length > 0)
                        {
                            actions.Add(new NavbarButtonInfo(INVALID_ACTION, "IDS_HOTSPOT_NEWSVENDOR"));
                        }

                        break;
                }

                foreach (var hp in g.currentRoom.Hotspots)
                {
                    if (!string.IsNullOrEmpty(hp.VirtualRoom) &&
                        !hp.VirtualRoom.Equals(g.virtualRoom, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    switch (hp.Name.ToUpperInvariant())
                    {
                        case "IDS_HOTSPOT_COMMODITYTRADER":
                            actions.Add(new NavbarButtonInfo("CommodityTrader", hp.Name));
                            break;
                        case "IDS_HOTSPOT_SHIPDEALER":
                            actions.Add(new NavbarButtonInfo("ShipDealer", hp.Name));
                            break;
                        case "IDS_HOTSPOT_EQUIPMENTDEALER":
                            actions.Add(new NavbarButtonInfo("EquipmentDealer", hp.Name));
                            break;
                    }
                }

                return actions.ToArray();
            }

            public void ChatEntered(ChatCategory category, string text)
            {
                g.session.OnChat(category, text);
            }
        }

        protected override void OnUnload()
        {
            Game.Typewriter.Clear();
            Game.Keyboard.TextInput -= Game_TextInput;
            Game.Keyboard.KeyDown -= Keyboard_KeyDown;
            Game.Mouse.MouseDown -= MouseOnMouseDown;
            if (ReferenceEquals(session.OnBaseNpcDialog, baseNpcDialogHandler))
                session.OnBaseNpcDialog = null;
            session.BaseNpcDialog = null;
            baseNpcObjects.Clear();
            baseNpcData.Clear();
            scene?.Dispose();
        }

        private bool ProcessCutscenes()
        {
            foreach (var ct in session.ActiveCutscenes)
            {
                if (processedPaths.Contains(ct.RefPath.ToLowerInvariant()))
                {
                    continue;
                }

                if (ct.Encounters.Count != 1)
                {
                    continue;
                }

                var n = ct.Encounters[0].Location!;

                // Force player to new room
                if (ct.Encounters[0].StartRoom != null &&
                    n[0].Equals(currentBase.Nickname, StringComparison.OrdinalIgnoreCase) &&
                    !ct.Encounters[0].StartRoom!.Equals(currentRoom.Nickname, StringComparison.OrdinalIgnoreCase))
                {
                    var rm = currentBase.Rooms.Get(ct.Encounters[0].StartRoom);
                    Game.ChangeState(new RoomGameplay(Game, session, baseId, rm));
                    return true;
                }

                if (!n[0].Equals(currentBase.Nickname, StringComparison.OrdinalIgnoreCase) ||
                    !n[1].Equals(currentRoom.Nickname, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                processedPaths.Add(ct.RefPath.ToLowerInvariant());

                if (ct.Encounters[0].Autoplay)
                {
                    NotifyAutoplayCharacterSelect(ct);
                    PlayScript(ct, CutsceneState.Regular);
                }
                else
                {
                    toPlay.Enqueue(ct);
                }
            }

            if (currentCutscene == null && toPlay.Count > 0)
            {
                ProcessNextCutscene();
            }

            return false;
        }

        private void NotifyAutoplayCharacterSelect(StoryCutsceneIni cutscene)
        {
            var encounter = cutscene.Encounters[0];
            var character = cutscene.Chars.FirstOrDefault();
            var location = encounter.Location;

            if (character == null || location == null || location.Length < 2)
            {
                return;
            }

            var name = character.Actor ?? character.Npc;
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            session.RpcServer.StoryNPCSelect(name, location[1], location[0]);
        }

        private enum CutsceneState
        {
            None,
            Offer,
            Decision,
            Accept,
            Reject,
            Regular
        }

        private CutsceneState cState = CutsceneState.None;

        private void PlayScript(StoryCutsceneIni ct, CutsceneState state)
        {
            ui.Visible = false;
            cState = CutsceneState.Regular;
            var scName = ct.Encounters[0].Action;

            if (!string.IsNullOrEmpty(ct.Encounters[0].Offer))
            {
                scName = ct.Encounters[0].Offer;
                cState = CutsceneState.Offer;
            }

            switch (state)
            {
                case CutsceneState.Decision:
                    scName = ct.Encounters[0].Decision;
                    cState = state;
                    break;
                case CutsceneState.Accept:
                    scName = ct.Encounters[0].Accept;
                    cState = state;
                    break;
                case CutsceneState.Reject:
                    scName = ct.Encounters[0].Reject;
                    cState = state;
                    break;
            }

            var script =
                new ThnScript(session.Game.GameData.VFS.ReadAllBytes(session.Game.GameData.Items.DataPath(scName)!),
                    session.Game.GameData.Items.ThornReadCallback, scName!);
            currentCutscene = ct;
            RoomDoSceneScript(script, ScriptState.Cutscene);
        }

        public void Launch()
        {
            if (!string.IsNullOrEmpty(currentRoom.LaunchScript?.DataPath))
            {
                RoomDoSceneScript(currentRoom.LaunchScript.LoadScript(), ScriptState.Launch);
            }
            else
            {
                SendLaunch();
            }
        }

        private void SendLaunch()
        {
            if (didLaunch)
            {
                return;
            }

            session.Launch();
            didLaunch = true;
        }

        private void Hud_OnManeuverSelected(string arg)
        {
            if (arg == "Pause")
            {
                if (!paused)
                {
                    paused = true;
                    ui.Event("Pause");
                }
                return;
            }

            if (arg == active)
            {
                return;
            }

            if (arg == INVALID_ACTION)
            {
                return;
            }

            Game.QueueUIThread(() => // Fixes stack trace
            {
                if (arg == LAUNCH_ACTION)
                {
                    Launch();
                    return;
                }

                var hotspot = currentRoom.Hotspots.Find((obj) => obj.Name == arg);

                switch (hotspot!.Behavior)
                {
                    case "ExitDoor":
                        var rm = currentBase.Rooms.Get(hotspot.Room);
                        FadeOut(0.6,
                            () => Game.ChangeState(new RoomGameplay(Game, session, baseId, rm,
                                hotspot.SetVirtualRoom)));
                        break;
                    case "VirtualRoom":
                        FadeOut(0.6,
                            () => Game.ChangeState(new RoomGameplay(Game, session, baseId, currentRoom, hotspot.Room)));
                        break;
                }
            });
        }

        private void Keyboard_KeyDown(KeyEventArgs e)
        {
            if (KeyCaptureContext.Capturing(Input.KeyCapture))
            {
                return;
            }

            if (ui.KeyboardGrabbed)
            {
                ui.OnKeyDown(e.Key, (e.Modifiers & KeyModifiers.Control) != 0);
            }
            else if (e.Key == Keys.Escape && ui.WantsEscape())
            {
                ui.OnEscapePressed();
            }
            else
            {
                if (e.Key == Keys.Escape && !paused)
                {
                    switch (currentState)
                    {
                        case ScriptState.Launch:
                            SendLaunch();
                            break;
                        case ScriptState.Cutscene:
                        case ScriptState.Enter:
                            SceneOnScriptFinished(waitingForFinish!);
                            break;
                    }
                }

                if (e.Key == Keys.F1 && !paused)
                {
                    paused = true;
                    ui.Event("Pause");
                }
            }
        }

        private void Game_TextInput(string text)
        {
            ui.OnTextEntry(text);
        }

        private void CreatePlayerEquipment()
        {
            if (playerShip.RenderComponent == null)
            {
                return;
            }

            foreach (var mount in session.Items.Where(x => !string.IsNullOrEmpty(x.Hardpoint)))
            {
                EquipmentObjectManager.InstantiateEquipment(playerShip, Game.ResourceManager, null,
                    EquipmentType.Cutscene, mount.Hardpoint, mount.Equipment!);
            }
        }

        private IEnumerable<ThnScript> GetMsnAmbients()
        {
            var r = virtualRoom ?? currentRoom.Nickname;
            var b = currentBase.Nickname;

            foreach (var x in session.Thns.Ambients.Where(x =>
                         x.Base.Equals(b, StringComparison.OrdinalIgnoreCase) &&
                         x.Room.Equals(r, StringComparison.OrdinalIgnoreCase)))
            {
                ThnScript? script = null;

                try
                {
                    script = new ThnScript(
                        session.Game.GameData.VFS.ReadAllBytes(session.Game.GameData.Items.DataPath(x.Script)!),
                        session.Game.GameData.Items.ThornReadCallback, x.Script);
                }
                catch (Exception e)
                {
                    FLLog.Error("Thn", $"Error loading Ambient script: {e}");
                }

                if (script != null)
                {
                    yield return script;
                }
            }
        }

        private void SwitchToRoom(bool dolanding)
        {
            Game.Saves.Selected = -1;
            session.RoomEntered(virtualRoom ?? currentRoom.Nickname, currentBase.Nickname);

            if (currentRoom.Music == null)
            {
                Game.Sound.StopMusic();
            }
            else
            {
                Game.Sound.PlayMusic(currentRoom.Music, 0, currentRoom.MusicOneShot);
            }

            if (session.PlayerShip != null)
            {
                playerShip = new GameObject(session.PlayerShip.ModelFile!.LoadFile(Game.ResourceManager)!,
                    Game.ResourceManager, true,
                    false);
                CreatePlayerEquipment();
                foreach (var part in session.PlayerDestroyedParts)
                {
                    playerShip.DisableCmpPart(part, null, Game.ResourceManager, out _);
                }
            }
            else
            {
                playerShip = new GameObject(); // Empty
            }


            var ctx = ThnRoomHandler.CreateContext(currentBase, currentRoom);
            ctx.PlayerShip = playerShip;

            if (playerShip.CoreEquipment.Engine != null)
            {
                ctx.PlayerEngine = playerShip.CoreEquipment.Engine;
                ctx.PlayerEngine.Active = false;
            }


            scene = new Cutscene(ctx, Game.GameData, Game.ResourceManager, Game.Sound,
                Game.RenderContext.CurrentViewport, Game);
            scene.ScriptFinished += SceneOnScriptFinished;

            sceneScripts = currentRoom.OpenScene().Concat(GetMsnAmbients()).ToArray();

            hasLandingAnimation = dolanding && !string.IsNullOrEmpty(currentRoom.LandScript?.DataPath);
            // naskah yang dipakai ruangan ini dan mana yang filenya tidak ketemu
            static string Thn(LibreLancer.Data.GameData.World.SceneScript x) =>
                $"{x.Thn.SourcePath}{(x.Thn.DataPath == null ? " (TIDAK ADA)" : "")}";
            FLLog.Info("Room", $"ini={currentRoom.SourceFile} set={currentRoom.SetScript?.SourcePath ?? "-"}" +
                $"{(currentRoom.SetScript?.SourcePath != null && currentRoom.SetScript.DataPath == null ? " (TIDAK ADA)" : "")} " +
                $"adegan={currentRoom.SceneScripts.Count}: {string.Join(", ", currentRoom.SceneScripts.Select(Thn))} " +
                $"pendaratan={currentRoom.LandScript?.SourcePath ?? "-"} awal={currentRoom.StartScript?.SourcePath ?? "-"}");

            DumpRoomIni();

            // sekali per sesi app: periksa naskah semua base sekaligus
            if (!allRoomsChecked)
            {
                allRoomsChecked = true;
                int rooms = 0, bad = 0, noLanding = 0;
                foreach (var b in Game.GameData.Items.Bases)
                {
                    foreach (var r in b.Rooms)
                    {
                        rooms++;
                        // ruangan tempat kapal diletakkan tapi tanpa naskah pendaratan
                        if (r.PlayerShipPlacement != null && r.LandScript?.SourcePath == null && ++noLanding <= 120)
                            FLLog.Info("CekBase", $"{b.Nickname}/{r.Nickname}: tanpa pendaratan, set={r.SetScript?.SourcePath ?? "-"} kamera={r.Camera ?? "-"}");
                        var scripts = new[] { r.SetScript, r.LandScript, r.LaunchScript, r.StartScript }
                            .Concat(r.SceneScripts.Select(x => x.Thn));
                        var missing = scripts.Where(x => x?.SourcePath != null && x.DataPath == null)
                            .Select(x => x!.SourcePath).ToArray();
                        var empty = r.SceneScripts.Count == 0 && r.StartScript?.SourcePath == null;
                        if (missing.Length == 0 && !empty)
                            continue;
                        if (++bad <= 80)
                            FLLog.Info("CekBase", $"{b.Nickname}/{r.Nickname}: " +
                                (empty ? "tanpa adegan " : "") + string.Join(", ", missing));
                    }
                }

                FLLog.Info("CekBase", $"selesai: {bad} dari {rooms} ruangan bermasalah, {noLanding} tanpa pendaratan");
            }

            // catatan diagnosis adegan pendaratan
            FLLog.Info("Room", $"masuk base={currentBase.Nickname} ruang={currentRoom.Nickname} mendarat={dolanding} " +
                $"naskahMendarat={currentRoom.LandScript?.DataPath ?? "-"} naskahAwal={currentRoom.StartScript?.DataPath ?? "-"} " +
                $"kapal={session.PlayerShip?.Nickname ?? "-"}");

            if (hasLandingAnimation)
            {
                RoomDoSceneScript(currentRoom.LandScript.LoadScript(), ScriptState.Enter);
            }
            else if (!string.IsNullOrEmpty(currentRoom.StartScript?.DataPath))
            {
                RoomDoSceneScript(currentRoom.StartScript.LoadScript(), ScriptState.Enter);
            }
            else
            {
                RoomDoSceneScript(null, ScriptState.None);
            }

            if (dolanding && !hasLandingAnimation)
                locationAnnouncementDelay = 5;
        }

        // posisi kamera, kapal dan benda adegan setelah ruangan tampil, untuk melacak base yang kosong
        private double roomCheckDelay;

        private void LogRoomPositions()
        {
            if (scene == null)
                return;
            var camera = scene.GetObject(currentRoom.Camera);
            var view = scene.CameraHandle;
            FLLog.Info("CekRuang", $"kamera ruang={currentRoom.Camera ?? "-"} posisi={camera?.Translate} arah={(camera == null ? null : Vector3.Transform(-Vector3.UnitZ, camera.Rotate))} " +
                $"fov={camera?.Camera?.FovH} znear={camera?.Camera?.Znear} zfar={camera?.Camera?.Zfar} posisiDipakai={view.Position} " +
                $"viewport={Game.RenderContext.CurrentViewport.Width}x{Game.RenderContext.CurrentViewport.Height} layar={Game.Width}x{Game.Height}");
            if (scene.Renderer != null)
            {
                var sl = scene.Renderer.SystemLighting;
                FLLog.Info("CekRuang", $"cahaya ambient={sl.Ambient} jumlahLampu={sl.Lights.Count}");
            }
            var marker = scene.GetObject(currentRoom.PlayerShipPlacement);
            var distShip = Vector3.Distance(view.Position, playerShip.Transform.Position);
            FLLog.Info("CekRuang", $"kapal posisi={playerShip.Transform.Position} jarakKamera={distShip:0} penanda={marker?.Translate} " +
                $"gambar={playerShip.RenderComponent?.GetType().Name ?? "TIDAK ADA"} totalObjek={scene.AllObjects.Count()}");
            // rincian model set ruangan: bagian yang punya mesh, aktif, dan batas jarak gambarnya
            foreach (var o in scene.AllObjects.Where(x => x.Object?.RenderComponent is Render.ModelRenderer &&
                                                          x.Name.StartsWith("SET", StringComparison.OrdinalIgnoreCase)))
            {
                var mr = (Render.ModelRenderer)o.Object!.RenderComponent!;
                var parts = mr.Model?.AllParts;
                FLLog.Info("CekRuang", $"set {o.Name}: bagian={parts?.Length ?? 0} " +
                    $"mesh={parts?.Count(x => x.Mesh != null) ?? 0} aktif={parts?.Count(x => x.Active) ?? 0} " +
                    $"radiusMaks={parts?.Max(x => x.Mesh?.Radius ?? 0) ?? 0:0} " +
                    $"lod={(mr.LODRanges == null ? "-" : string.Join("/", mr.LODRanges))} " +
                    $"skalaJarak={AssistOptions.DrawScale}");
            }
            foreach (var o in scene.AllObjects.Where(x => x.Object != null).Take(40))
                FLLog.Info("CekRuang", $"{o.Name}: posisi={o.Translate} gambar={o.Object!.RenderComponent?.GetType().Name ?? "TIDAK ADA"}");
        }

        // isi ini ruangan apa adanya (file BINI ikut terbaca), untuk melacak base yang kosong
        private void DumpRoomIni()
        {
            try
            {
                var items = Game.GameData.Items;
                var path = items.DataPath(currentRoom.SourceFile) ?? currentRoom.SourceFile;
                foreach (var section in LibreLancer.Data.Ini.IniFile.ParseFile(path, items.VFS))
                {
                    FLLog.Info("RoomIni", $"[{section.Name}]");
                    foreach (var entry in section)
                        FLLog.Info("RoomIni", $"  {entry.Name} = {string.Join(", ", entry.Select(v => v.ToString()))}");
                }
            }
            catch (Exception ex)
            {
                FLLog.Warning("RoomIni", $"{currentRoom.SourceFile}: {ex.Message}");
            }
        }

        private Vector2 ScreenPosition(Vector3 worldPos)
        {
            var clipSpace = Vector4.Transform(new Vector4(worldPos, 1), scene!.CameraHandle.ViewProjection);
            var ndc = clipSpace / clipSpace.W;
            var viewSize = new Vector2(Game.Width, Game.Height);
            var windowSpace = new Vector2(
                ((ndc.X + 1.0f) / 2.0f) * Game.Width,
                ((1.0f - ndc.Y) / 2.0f) * Game.Height
            );
            return windowSpace;
        }

        private static bool allRoomsChecked;

        private class RTCHotspot
        {
            public ThnSceneObject obj;
            public StoryCutsceneIni ini;
            public string npc;

            public RTCHotspot(ThnSceneObject obj, StoryCutsceneIni ini, string npc)
            {
                this.obj = obj;
                this.ini = ini;
                this.npc = npc;
            }
        }

        private bool GetRay(int mX, int mY, out Vector3 origin, out Vector3 direction)
        {
            var cam = scene?.CameraHandle;
            if (cam == null)
            {
                direction = origin = Vector3.Zero;
                return false;
            }
            var cameraProjection = cam.Projection;
            var cameraView = cam.View;
            var end = Vector3Ex.UnProject(new Vector3(mX, mY, 1f), cameraProjection, cameraView,
                new Vector2(Game.Width, Game.Height));
            origin = Vector3Ex.UnProject(new Vector3(mX, mY, 0), cameraProjection, cameraView,
                new Vector2(Game.Width, Game.Height));
            direction = (end - origin).Normalized();
            return true;
        }

        private RTCHotspot? GetHotspot(int mX, int mY)
        {
            if (!GetRay(mX, mY, out var origin, out var direction))
                return null;
            RTCHotspot? result = null;
            float maxT = float.MaxValue;
            foreach (var hp in hotspots)
            {
                if (hp.obj.Raycast(ref maxT, origin, direction))
                {
                    result = hp;
                }
            }
            return result;
        }

        private BaseNpc? GetBaseNpcHotspot(int mX, int mY)
        {
            if (!GetRay(mX, mY, out var origin, out var direction))
                return null;
            BaseNpc? result = null;
            float maxT = float.MaxValue;

            foreach (var entry in baseNpcObjects)
            {
                var screen = ScreenPosition(entry.Value.GetTransform().Position);
                if (!baseNpcData.TryGetValue(entry.Key, out var npc))
                    continue;
                if (entry.Value.Raycast(ref maxT, origin, direction))
                    result = npc;
            }

            return result;
        }

        private Cursor GetBaseNpcCursor(BaseNpc npc)
        {
            if (consumedBaseNpcInteractions.Contains(npc.Nickname) &&
                npcCursors.TryGetValue("talk_blowoff", out var consumedCursor))
            {
                return consumedCursor;
            }

            baseNpcRumors.TryGetValue(npc.Nickname, out var rumor);
            baseNpcBribes.TryGetValue(npc.Nickname, out var bribe);
            if (!BaseNpcRules.CanHearRumors(npc.Affiliation, session.PlayerReputations))
                rumor = null;
            var reputation = session.PlayerReputations.GetReputation(npc.Affiliation);
            var name = BaseNpcPopulation.GetInteractionCursor(
                npc,
                session.MissionOffers.Length > 0,
                rumor,
                bribe,
                reputation);
            return npcCursors.TryGetValue(name, out var interactionCursor)
                ? interactionCursor
                : talk_story;
        }

        private void ProcessNextCutscene()
        {
            var ct = toPlay.Dequeue();
            int position = 0;
            int i = 0;

            foreach (var npc in ct.Chars)
            {
                var obj = new GameObject() { Nickname = npc.Actor };
                var costumeName = Game.GameData.GetCostumeForNPC(npc.Npc!)!;
                var costume = Game.GameData.Items.Costumes.Get(costumeName)!;
                string spot = npc.Spot!;

                if (string.IsNullOrEmpty(spot))
                {
                    spot = ct.Reserves[0].Spot[position++];
                }

                RemoveBaseNpcAt(spot);

                var thnObj = ThnRoomHandler.AddNpc(
                    scene,
                    Game.ResourceManager,
                    Game.GameData.GetCharacterAnimations(),
                    npc.Actor!,
                    spot,
                    null, // Story npcs don't have generic voices assigned
                    costume.Head,
                    costume.Body,
                    costume.RightHand,
                    costume.LeftHand,
                    costume.Accessory,
                    session.Game.GameData.Items.ResolveThn(npc.Fidget)
                );
                if (i == 0)
                {
                    hotspots.Add(new RTCHotspot(thnObj, ct, npc.Npc!));
                }
                i++;
            }
        }

        private ThnScript? skipped;
        private bool skipDone;

        private void UpdateTouch()
        {
            var canSkip = currentState != ScriptState.None && waitingForFinish != null &&
                          waitingForFinish != skipped && cState != CutsceneState.Decision;
            TouchControls.Set(canSkip ? 2 : 0);
            if (TouchControls.Skip && canSkip && scene != null)
            {
                skipped = waitingForFinish;
                skipDone = false;
                for (int i = 0; i < 20000 && !skipDone; i++)
                    scene._Update(0.1);
            }
            TouchControls.Skip = false;
        }

        private void SceneOnScriptFinished(ThnScript obj)
        {
            if (obj == waitingForFinish) skipDone = true;

            waitObjectiveFrames = 50;

            if (waitingForFinish == null || obj != waitingForFinish)
            {
                return;
            }

            if (currentCutscene != null)
            {
                if (cState == CutsceneState.Decision)
                {
                    return;
                }

                FadeOut(0.25, () =>
                {
                    RoomDoSceneScript(null, ScriptState.None);
                    ui.Visible = true;
                    FLLog.Info("Thn", "Finished cutscene");

                    if (cState == CutsceneState.Regular ||
                        cState == CutsceneState.Accept ||
                        cState == CutsceneState.Reject)
                    {
                        var finishedCutscene = currentCutscene;
                        session.FinishCutscene(finishedCutscene);

                        if (finishedCutscene.Encounters[0].RelocatePlayer != null)
                        {
                            var relocate = finishedCutscene.Encounters[0].RelocatePlayer!;
                            currentCutscene = null;
                            if (relocate.Equals("Spaceflight", StringComparison.OrdinalIgnoreCase))
                            {
                                SendLaunch();
                            }
                            else
                            {
                                var rm = currentBase.Rooms.Get(relocate);
                                Game.ChangeState(new RoomGameplay(Game, session, baseId, rm));
                            }
                        }
                        else
                        {
                            currentCutscene = null;

                            if (toPlay.Count > 0)
                            {
                                ProcessNextCutscene();
                            }
                        }
                    }
                    else if (cState == CutsceneState.Offer)
                    {
                        PlayScript(currentCutscene, CutsceneState.Decision);
                        ui.Event("MissionOffer", currentCutscene.Encounters[0].MissionTextId);
                    }

                    FadeIn(0.2, 0.25);
                });
            }
            else if (currentState == ScriptState.Launch)
            {
                SendLaunch();
            }
            else
            {
                if (hasLandingAnimation && currentState == ScriptState.Enter && locationAnnouncementDelay >= 0)
                    locationAnnouncementDelay = 5;
                currentState = ScriptState.None;
                SetRoomCameraAndShip();
                animatingLetterbox = true;
            }
        }

        private IEnumerable<ThnScript> Scripts(params IEnumerable<ThnScript?>?[] objects)
        {
            return objects.OfType<IEnumerable<ThnScript?>>().SelectMany(obj => obj).OfType<ThnScript>();
        }

        private HashSet<string> GetStorySpots()
        {
            var spots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IEnumerable<StoryCutsceneIni> stories = toPlay;
            if (currentCutscene != null)
                stories = stories.Append(currentCutscene);

            foreach (var ct in stories)
            {
                foreach (var spot in ct.Reserves.SelectMany(x => x.Spot))
                    spots.Add(spot);
                foreach (var ch in ct.Chars.Where(x => !string.IsNullOrEmpty(x.Spot)))
                    spots.Add(ch.Spot!);
            }

            return spots;
        }

        private void RemoveBaseNpcAt(string spot)
        {
            foreach (var name in baseNpcSpots
                         .Where(x => x.Value.Equals(spot, StringComparison.OrdinalIgnoreCase))
                         .Select(x => x.Key)
                         .ToArray())
            {
                if (baseNpcObjects.Remove(name, out var obj))
                    scene!.RemoveObject(obj);
                baseNpcData.Remove(name);
                baseNpcRumors.Remove(name);
                baseNpcBribes.Remove(name);
                baseNpcSpots.Remove(name);
            }
        }

        private void PopulateRoomNpcs()
        {
            baseNpcObjects.Clear();
            baseNpcData.Clear();
            baseNpcRumors.Clear();
            baseNpcBribes.Clear();
            baseNpcSpots.Clear();

            if (scene == null || currentRoom.SetScript == null)
                return;

            RoomNpcSpot[] spots;
            try
            {
                spots = ThnRoomHandler.GetSpots(currentRoom);
            }
            catch (Exception ex)
            {
                FLLog.Error("NPC", ex.Message);
                return;
            }

            var random = new Random();
            var assignments = BaseNpcPopulation.Select(
                currentRoom,
                spots,
                Game.GameData.Items,
                random);

            // Kursi tokoh cerita tidak boleh diisi pengunjung acak
            var storySpots = GetStorySpots();

            foreach (var assignment in assignments)
            {
                if (storySpots.Contains(assignment.SceneSpot))
                    continue;
                // Saat cutscene cerita, pengunjung acak tidak dimunculkan
                if (currentState == ScriptState.Cutscene && !assignment.Fixed)
                    continue;

                var marker = scene.GetObject(assignment.SceneSpot);
                if (marker == null)
                    continue;

                var appearance = BaseNpcPopulation.ResolveAppearance(assignment.Npc);
                if (!appearance.HasBody)
                    continue;

                try
                {
                    var npcObject = ThnRoomHandler.AddNpc(
                        scene,
                        Game.ResourceManager,
                        Game.GameData.GetCharacterAnimations(),
                        assignment.Npc.Nickname,
                        assignment.SceneSpot,
                        assignment.Npc.Voice,
                        appearance.Head,
                        appearance.Body,
                        appearance.RightHand,
                        appearance.LeftHand,
                        appearance.Accessory,
                        assignment.FidgetScript);

                    baseNpcObjects[assignment.Npc.Nickname] = npcObject;
                    baseNpcSpots[assignment.Npc.Nickname] = assignment.SceneSpot;
                    baseNpcData[assignment.Npc.Nickname] = assignment.Npc;
                    baseNpcRumors[assignment.Npc.Nickname] = assignment.SelectedRumor;
                }
                catch (Exception ex)
                {
                    FLLog.Error("NPC", ex.Message);
                }
            }

            var spawnedAssignments = assignments
                .Where(x => baseNpcData.ContainsKey(x.Npc.Nickname))
                .ToArray();
            foreach (var entry in BaseNpcPopulation.SelectBribes(
                         spawnedAssignments,
                         session.PlayerReputations,
                         random))
            {
                baseNpcBribes[entry.Key] = entry.Value;
            }
        }

        private void SetRoomCameraAndShip()
        {
            Debug.Assert(scene != null, nameof(scene) + " != null");

            if (currentRoom.Camera != null)
            {
                scene.SetCamera(currentRoom.Camera);
            }

            roomCheckDelay = 1.5;
            var shipMarker = scene.GetObject(currentRoom.PlayerShipPlacement);
            FLLog.Info("Room", $"kamera={currentRoom.Camera ?? "-"} ada={scene.GetObject(currentRoom.Camera) != null} " +
                $"tempatKapal={currentRoom.PlayerShipPlacement ?? "-"} ada={shipMarker != null}");

            if (shipMarker == null)
            {
                return;
            }
            var childTransform = playerShip.HardpointExists("HpMount")
                ? playerShip.GetHardpoint("HpMount")!.Transform.Inverse()
                : Transform3D.Identity;
            // Set up object
            var thnObject = new ThnSceneObject()
            {
                Name = $"$$_PLAYER_SHIP",
                Object = playerShip,
            };
            thnObject.Attachments.Add(
                new ThnAttachment(new ThnObjectParent(shipMarker, null, null) { ChildOffset = childTransform })
                {
                    Position = true, Orientation = true
                });
            scene.AddObject(thnObject);
        }

        private void RoomDoSceneScript(ThnScript? sc, ScriptState state)
        {
            hotspots = [];
            firstFrame = true;
            currentState = state;

            if (sc == null)
            {
                currentState = ScriptState.None;
            }

            waitingForFinish = sc;
            if (hasLandingAnimation && state == ScriptState.Enter && sc != null)
                locationAnnouncementDelay = Math.Max(0, sc.Duration - 8);
            scene!.BeginScene(Scripts(sceneScripts, [sc]));
            PopulateRoomNpcs();
            string[] ships = [];

            if (session.Ships != null)
            {
                ships = session.Ships.Select(x => Game.GameData.Items.Ships.Get(x.ShipCRC)!.Nickname).ToArray();
            }

            for (int i = 0; (i < ships.Length && i < currentRoom.ForSaleShipPlacements.Count); i++)
            {
                var marker = scene.GetObject(currentRoom.ForSaleShipPlacements[i]);

                if (marker == null)
                {
                    FLLog.Error("Base", "Couldn't display " + ships[i] + " on " + currentRoom.ForSaleShipPlacements[i]);
                    continue;
                }

                var toSellShip = Game.GameData.Items.Ships.Get(ships[i])!;
                // Set up object
                var thnObject = new ThnSceneObject()
                {
                    Name = $"$$_SOLD_SHIP_{i}",
                    Object = new GameObject(toSellShip.ModelFile!.LoadFile(Game.ResourceManager)!, Game.ResourceManager,
                        true, false),
                };
                var offset = Transform3D.Identity;
                if (thnObject.Object.HardpointExists("HpMount"))
                {
                    offset = thnObject.Object.GetHardpoint("HpMount")!.Transform.Inverse();
                }

                thnObject.Attachments.Add(
                    new ThnAttachment(new ThnObjectParent(marker, null, null) { ChildOffset = offset })
                    {
                        Position = true, Orientation = true
                    });
                scene.AddObject(thnObject);
            }

            if (sc == null)
            {
                SetRoomCameraAndShip();
                letterboxAmount = -1;
                ui.Visible = true;
            }
            else
            {
                ui.Visible = false;
                letterboxAmount = 1;
            }

            if (cState == CutsceneState.Decision)
            {
                letterboxAmount = -1;
            }
        }

        public override void Update(double delta)
        {
            if (roomCheckDelay > 0 && (roomCheckDelay -= delta) <= 0)
                LogRoomPositions();

            waitObjectiveFrames--;

            if (waitObjectiveFrames < 0)
            {
                waitObjectiveFrames = 0;
            }

            UpdateTouch();
            session.Update();

            if (!paused && locationAnnouncementDelay >= 0)
            {
                locationAnnouncementDelay -= delta;
                if (locationAnnouncementDelay <= 0)
                {
                    locationAnnouncementDelay = -1;
                    var location = Game.GameData.GetString(currentBase.IdsName);
                    var system = Game.GameData.GetString(starSystem.IdsName);
                    var prefix = isPlanet ? "PLANET " : string.Empty;
                    Game.Typewriter.PlayString($"{prefix}{location}, {system} SYSTEM.",
                        TypewriterStyle.LocationEntry);
                }
            }

            if (ProcessCutscenes())
            {
                return;
            }

            if (scene != null)
            {
                if (paused)
                {
                    scene.Update(0);
                }
                else
                {
                    scene.Update(firstFrame ? 0 : delta);
                }
            }

            firstFrame = false;

            if (!firstFrame)
            {
                if (session.Popups.Count > 0 && session.Popups.TryDequeue(out var popup))
                {
                    FLLog.Debug("Room", "Displaying popup");
                    ui.Event("Popup", popup.Title, popup.Contents, popup.ID);
                }
            }

            ui.Update(Game, delta);
            Game.TextInputEnabled = ui.KeyboardGrabbed;
        }

        public override void Draw(double delta)
        {
            RenderMaterial.VertexLighting = true;

            if (scene != null)
            {
                if (letterboxAmount > 0)
                {
                    Game.RenderContext.ClearColor = Color4.Black;
                    Game.RenderContext.ClearColorOnly();
                    var newRatio = ((double) Game.Width / Game.Height) * 1.39;
                    var newHeight = Game.Width / newRatio;
                    var diff = (Game.Height - newHeight);
                    var vp = Game.RenderContext.CurrentViewport;
                    vp.Y = (int) ((diff / 2) * letterboxAmount);
                    vp.Height = (int) (Game.Height - (diff) * letterboxAmount);
                    Game.RenderContext.PushViewport(vp.X, vp.Y, vp.Width, vp.Height);
                    Game.RenderContext.PushScissor(new Rectangle(vp.X, vp.Y, vp.Width, vp.Height), false);
                }

                scene.UpdateViewport(Game.RenderContext.CurrentViewport, (float) Game.Width / Game.Height);
                scene.Draw(delta, Game.RenderContext.CurrentViewport.Width, Game.RenderContext.CurrentViewport.Height);

                if (letterboxAmount > 0)
                {
                    Game.RenderContext.PopScissor();
                    Game.RenderContext.PopViewport();
                }
            }

            ui.RenderWidget(delta);
            DoFade(delta);

            if (animatingLetterbox)
            {
                letterboxAmount -= delta * 4.5;

                if (letterboxAmount < 0)
                {
                    letterboxAmount = -1;
                    animatingLetterbox = false;
                    ui.Visible = true;
                }
            }

            Game.Debug.Draw(delta, () =>
            {
                ImGui.Text($"Room: {currentRoom.Nickname}");
                ImGui.Text($"Virtual: {virtualRoom ?? "NONE"}");
            }, () =>
            {
                Game.Debug.MissionWindow(session.GetTriggerInfo());
                Game.Debug.ObjectsWindow(scene!.World.Objects, ref debugSelected);
            });

            if (ui is { Visible: true, HasModal: false } && nextObjectiveUpdate != 0 && waitObjectiveFrames <= 0)
            {
                ui.Event("ObjectiveUpdate", nextObjectiveUpdate);
                nextObjectiveUpdate = 0;
            }

            if (ui.Visible || ui.HasModal || Game.Debug.Enabled)
            {
                var dlist = Game.RenderContext.Renderer2D.CreateDrawList();
                if (ui.MouseWanted(Game.Mouse.X, Game.Mouse.Y))
                {
                    cursor.Draw(dlist, Game.Mouse, Game.TotalTime);
                }
                else if (GetHotspot(Game.Mouse.X, Game.Mouse.Y) is not null)
                {
                    talk_story.Draw(dlist, Game.Mouse, Game.TotalTime);
                }
                else if (GetBaseNpcHotspot(Game.Mouse.X, Game.Mouse.Y) is { } npc)
                {
                    GetBaseNpcCursor(npc).Draw(dlist, Game.Mouse, Game.TotalTime);
                }
                else
                {
                    cursor.Draw(dlist, Game.Mouse, Game.TotalTime);
                }
                dlist.Render();
            }
        }

        public override void Exiting()
        {
            session.OnExit();
        }

        public void OnUpdateInventory()
        {
            uiApi.Trader.UpdateInventory();
        }

        public void OnUpdatePlayerShip()
        {
            CreatePlayerEquipment();
        }
    }
}
