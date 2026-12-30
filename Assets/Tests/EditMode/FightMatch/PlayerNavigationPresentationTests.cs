using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FightMatch.Application;
using FightMatch.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.EventSystems;
using static FightMatch.Core.Tests.PlayerSessionTestData;
using static FightMatch.Core.Tests.PlayerRosterTestData;
using static FightMatch.Core.Tests.NavigationAssertions;

namespace FightMatch.Core.Tests
{
    public sealed class PlayerNavigationPresentationTests
    {
        [Test]
        public void CH1_UI_LevelFourCanGrowThroughNormalSettlementAndReenterTeachingWithoutAnotherGift()
        {
            var bytes = System.IO.File.ReadAllBytes("Generated/FightMatch/Localization/ChapterOneTrial-r3/fm-text-v1.json");
            Assert.IsTrue(FightMatch.Host.FightMatchLocalizationCatalogParser.TryParse(bytes,
                FightMatch.Content.PublishedContentCodec.Sha256(bytes), 310, out var source, out var error), error);
            // Reuse G01's isolated authoring input; no production profile or intermediate XP is edited.
            using (var r = new ChapterTeachingRig(new ChapterTeachingFixture(initiallyOpenBoss: true,
                initialWarriorLevel: 4, earlyMageCardReward: true)))
            using (var controller = new PlayerNavigationController(r.Session, Budget(), () => Budget()))
            using (var font = new ChapterTransientTestFont())
            using (var panel = new NavigationPanel(controller, font.BindRoot))
            {
                panel.View.Bind(controller, new LocalizationService(source, SystemLanguage.English));
                var settledAttempts = new HashSet<string>(StringComparer.Ordinal);
                Action winOpenLevel = () => {
                    Assert.Less(settledAttempts.Count, 16, "Bound normal settlements; stop as soon as Warrior reaches Lv5.");
                    panel.Click(NavigationPanel.Row("navigation.MapAdventure")); panel.Click("fm.action.map.level01");
                    Assert.AreEqual(PlayerNavigationRoute.Preparation, controller.View.Route);
                    Assert.AreEqual(ChapterTeachingFixture.LevelId(1), controller.View.Context.LevelId);
                    var before = r.Head; var beforeWarrior = before.Business.Roster.Find(r.WarriorId);
                    var files = CopyFiles(r.Storage.Files);
                    panel.Click("fm.action.entry.enter");
                    Assert.AreSame(before, r.Head); SameFiles(files, r.Storage.Files);
                    Assert.IsNotNull(controller.View.HostRequest);
                    Assert.AreEqual(PlayerNavigationTargetKind.BattleSelectionRequested, controller.View.HostRequest.Kind);
                    using (var battle = new PlayerBattleController(r.Session, r.Battle, Budget(), () => Time(), () => Budget()))
                    {
                        var entry = battle.AcceptHost(controller.View.HostRequest);
                        Assert.IsNotNull(entry.Result, entry.Status); Is(entry.Result);
                        Assert.AreEqual(PlayerBattleRoute.Battle, entry.Route);
                    }
                    var attempt = r.Head.Business.ActiveHistory.CurrentRun.Baseline.Entry.AttemptId;
                    Assert.IsTrue(settledAttempts.Add(attempt), "Every round must be a new normal attempt.");
                    // Production attack and settlement harness, not a simulated reward or a device/gesture claim.
                    r.Win(); r.Settle();
                    Assert.IsNull(r.Head.Business.ActiveHistory); Assert.IsNull(r.Head.Continuation);
                    var after = r.Head.Business.Roster.Find(r.WarriorId);
                    Assert.AreEqual(beforeWarrior.BaseRewards.Count + 1, after.BaseRewards.Count);
                    var reward = after.BaseRewards.Single(x => x.AttemptId == attempt);
                    Assert.IsTrue(reward.Amount > 0, "The settled attempt must award real Warrior experience.");
                    Assert.IsTrue(after.Level > beforeWarrior.Level ||
                        after.Level == beforeWarrior.Level && after.Experience > beforeWarrior.Experience,
                        "Each normal settlement must advance Warrior growth, including the level boundary.");
                    controller.Refresh();
                };
                winOpenLevel();
                var warriorBeforeCards = r.Head.Business.Roster.Find(r.WarriorId);
                Assert.AreEqual(4, (int)warriorBeforeCards.Level);
                panel.Click(NavigationPanel.Row("navigation.Team")); panel.Click(FightMatchViewId.Member(r.MageId));
                panel.Click(NavigationPanel.Row("navigation.MapAdventure"));
                var bossButton = NavigationPanel.Row("level." + FightMatch.Presentation.PlayerNavigationView.Key(
                    r.Fixture.Publication.Binding.PackageId, r.Fixture.Publication.Binding.ContentFingerprint,
                    r.LevelBinding.LevelId, r.LevelBinding.CanonicalLevelVersion));
                panel.Click(bossButton);
                Assert.AreEqual(PlayerNavigationRoute.CommittedResult, controller.View.Route);
                panel.Click(NavigationPanel.Row("save.Return"));
                Assert.AreEqual("TeachingLearningRequired", controller.View.TeachingAdmissionReason);
                var originalGift = controller.View.Teaching.Gift.OperationId;
                Assert.AreEqual(1, (int)r.CertificateCount);
                Assert.IsFalse(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("teaching.Learn")).interactable);
                Assert.IsNull(r.Head.Business.ActiveHistory);

                // G01 already covers the exact card quote and bilingual matrix; here retain its Mage selection
                // while proving that the under-level Warrior can leave, grow normally and return to learning.
                var card = r.Fixture.Publication.Definitions.GetPermanentDefinitions().Records.Single(x =>
                    x.Kind == CandidatePermanentDefinitionKind.Card);
                panel.Click(NavigationPanel.Row("teaching.Card." + card.Id));
                panel.Find<TMPro.TMP_InputField>(NavigationPanel.Row("permanent.Quantity")).text = "3";
                panel.Click(NavigationPanel.Row("permanent.Preview"));
                Assert.AreEqual(r.MageId, controller.View.Confirmation.Quote.CharacterId);
                panel.Click(NavigationPanel.Row("save.Confirm")); panel.Click(NavigationPanel.Row("save.Return"));
                Assert.AreEqual(warriorBeforeCards.Level, r.Head.Business.Roster.Find(r.WarriorId).Level);
                Assert.AreEqual(warriorBeforeCards.Experience, r.Head.Business.Roster.Find(r.WarriorId).Experience);
                Assert.AreEqual(0, (int)r.Head.Business.Inventory.Holdings.Single(x => x.ItemId == card.Id).T);
                Assert.IsFalse(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("teaching.Learn")).interactable);
                while (r.Head.Business.Roster.Find(r.WarriorId).Level < 5) winOpenLevel();
                Assert.AreEqual(5, (int)r.Head.Business.Roster.Find(r.WarriorId).Level);
                Assert.Greater(settledAttempts.Count, 1, "Returning alone is not evidence of normal growth.");

                var grown = r.Head; var grownFiles = CopyFiles(r.Storage.Files);
                panel.Click(NavigationPanel.Row("navigation.MapAdventure")); panel.Click(bossButton);
                Assert.AreEqual(PlayerNavigationRoute.Preparation, controller.View.Route);
                Assert.AreEqual(r.LevelBinding.LevelId, controller.View.Context.LevelId);
                Assert.AreSame(grown, r.Head); SameFiles(grownFiles, r.Storage.Files);
                Assert.AreEqual(originalGift, controller.View.Teaching.Gift.OperationId);
                Assert.AreEqual(1, r.Head.Business.Progression.GetPermanentEffects().Count(x =>
                    x.Quote.Kind == CandidatePermanentKind.BeginTeachingGift));
                Assert.AreEqual(1, (int)r.CertificateCount);
                Assert.AreEqual("TeachingLearningRequired", controller.View.TeachingAdmissionReason);
                Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("teaching.Learn")).interactable);
                Assert.IsFalse(panel.Find<UnityEngine.UI.Button>("fm.action.entry.enter").interactable);
                Assert.IsNull(r.Head.Business.ActiveHistory);

                panel.Click(NavigationPanel.Row("teaching.Learn")); panel.Click(NavigationPanel.Row("permanent.Preview"));
                Assert.AreEqual(CandidatePermanentKind.LearnSkill, controller.View.Confirmation.Quote.Kind);
                Assert.AreEqual(r.WarriorId, controller.View.Confirmation.Quote.CharacterId);
                panel.Click(NavigationPanel.Row("save.Cancel"));
                Assert.AreSame(grown, r.Head); SameFiles(grownFiles, r.Storage.Files);
                Assert.IsNull(controller.View.Teaching.Learning);
                panel.Click(NavigationPanel.Row("teaching.Learn")); panel.Click(NavigationPanel.Row("permanent.Preview"));
                panel.Click(NavigationPanel.Row("save.Confirm")); panel.Click(NavigationPanel.Row("save.Return"));
                Assert.AreEqual(r.WarriorId, controller.View.Teaching.Learning.Quote.CharacterId);
                Assert.AreEqual(1, r.Head.Business.Progression.GetPermanentEffects().Count(x =>
                    x.Quote.Kind == CandidatePermanentKind.LearnSkill));
                Assert.AreEqual(originalGift, controller.View.Teaching.Gift.OperationId);
                Assert.AreEqual(0, (int)r.CertificateCount);
                Assert.AreEqual("TeachingExplanationRequired", controller.View.TeachingAdmissionReason);
                Assert.IsNull(controller.View.Teaching.Explanation); Assert.IsNull(r.Head.Business.ActiveHistory);
                Assert.IsFalse(panel.Find<UnityEngine.UI.Button>("fm.action.entry.enter").interactable);
            }
        }

        [Test]
        public void CH1_UI_TeachingExplanationFitsActualBilingualTextWithoutCoveringAdjacentActions()
        {
            var bytes = System.IO.File.ReadAllBytes("Generated/FightMatch/Localization/ChapterOneTrial-r3/fm-text-v1.json");
            Assert.IsTrue(FightMatch.Host.FightMatchLocalizationCatalogParser.TryParse(bytes,
                FightMatch.Content.PublishedContentCodec.Sha256(bytes), 310, out var source, out var error), error);
            using (var r = new ChapterTeachingRig(new ChapterTeachingFixture(initiallyOpenBoss: true)))
            {
                r.Gift(); r.Learn();
                var head = r.Head; var files = CopyFiles(r.Storage.Files);
                using (var controller = new PlayerNavigationController(r.Session, Budget()))
                using (var font = new ChapterTransientTestFont())
                using (var panel = new NavigationPanel(controller, root => {
                    font.BindRoot(root);
                    var canvas = root.GetComponentInChildren<Canvas>(true);
                    canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                    canvas.renderMode = RenderMode.WorldSpace; canvas.transform.localScale = Vector3.one; canvas.scaleFactor = 1;
                    var fitter = root.GetComponentInChildren<SafeAreaFitter>(true); fitter.enabled = false;
                    var safe = (RectTransform)fitter.transform; safe.anchorMin = safe.anchorMax = Vector2.zero;
                    safe.sizeDelta = new Vector2(508, 920);
                }))
                {
                    var localization = new LocalizationService(source, SystemLanguage.English);
                    panel.View.Bind(controller, localization);
                    controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.Preparation,
                        LevelId = r.LevelBinding.LevelId, LevelVersion = r.LevelBinding.CanonicalLevelVersion,
                        Binding = r.Fixture.Publication.Binding })();
                    Assert.AreEqual("TeachingExplanationRequired", controller.View.TeachingAdmissionReason);
                    foreach (var locale in new[] { LocaleId.En, LocaleId.ZhHans })
                    {
                        localization.SetLocale(locale); Canvas.ForceUpdateCanvases();
                        var explanation = panel.Find<LocalizedTmpText>(NavigationPanel.Row("teaching.Explanation"));
                        Assert.IsNull(explanation.DiagnosticCode);
                        Assert.AreEqual(localization.Resolve("fm.ch1.tutorial.taunt.explanation", null).Text, explanation.Target.text);
                        Assert.Greater(explanation.Target.text.Length, 80, "Use the real long explanation, not a shortened test label.");
                        explanation.Target.ForceMeshUpdate(true);
                        Assert.GreaterOrEqual(explanation.Target.rectTransform.rect.height + .1f, explanation.Target.preferredHeight);
                        var parent = (RectTransform)explanation.transform.parent;
                        Func<RectTransform, Rect> bounds = rect => {
                            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                            var lower = parent.InverseTransformPoint(corners[0]); var upper = parent.InverseTransformPoint(corners[2]);
                            return Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
                        };
                        var body = bounds(explanation.Target.rectTransform);
                        var cards = parent.GetComponentsInChildren<FightMatchViewId>().Where(x =>
                            x.Id.StartsWith(NavigationPanel.Row("teaching.Card."), StringComparison.Ordinal)).ToArray();
                        Assert.IsNotEmpty(cards);
                        foreach (var card in cards) Assert.GreaterOrEqual(bounds((RectTransform)card.transform).yMin, body.yMax,
                            "Explanation must start below the experience-card controls.");
                        var acknowledge = panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("teaching.Explain"));
                        Assert.GreaterOrEqual(body.yMin, bounds((RectTransform)acknowledge.transform).yMax,
                            "The complete explanation must end before its acknowledgment control.");
                        var scroll = parent.GetComponentInParent<UnityEngine.UI.ScrollRect>(true);
                        scroll.StopMovement(); scroll.verticalNormalizedPosition = 0; Canvas.ForceUpdateCanvases();
                        var visible = new Vector3[4]; ((RectTransform)acknowledge.transform).GetWorldCorners(visible);
                        foreach (var corner in visible)
                        {
                            var point = scroll.viewport.InverseTransformPoint(corner);
                            Assert.GreaterOrEqual(point.y, scroll.viewport.rect.yMin - .1f);
                            Assert.LessOrEqual(point.y, scroll.viewport.rect.yMax + .1f);
                        }
                        Assert.AreSame(head, r.Head); SameFiles(files, r.Storage.Files);
                    }
                    panel.Click(NavigationPanel.Row("teaching.Explain")); panel.Click(NavigationPanel.Row("permanent.Preview"));
                    var preview = panel.Find<LocalizedTmpText>(NavigationPanel.Row("save.TeachingExplanation"));
                    Canvas.ForceUpdateCanvases(); preview.Target.ForceMeshUpdate(true);
                    Assert.GreaterOrEqual(preview.Target.rectTransform.rect.height + .1f, preview.Target.preferredHeight);
                    panel.Click(NavigationPanel.Row("save.Cancel"));
                    Assert.IsNull(controller.View.Teaching.Explanation); Assert.IsNull(r.Head.Business.ActiveHistory);
                    Assert.AreSame(head, r.Head); SameFiles(files, r.Storage.Files);
                }
            }
        }

        [UnityTest]
        public IEnumerator CH1_UI_FormationPreviewFitsBothLanguagesAndCancelsWithoutWrites()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                yield return null; yield return null;
                panel.Click(NavigationPanel.Row("navigation.Team"));
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.front")).value = 0;
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.middle")).value = 1;
                var head = r.Head; var files = r.Files();
                panel.Click("fm.action.party.confirm");
                foreach (var locale in new[] { LocaleId.En, LocaleId.ZhHans })
                {
                    panel.Localization.SetLocale(locale); Canvas.ForceUpdateCanvases();
                    var body = panel.Find<LocalizedTmpText>(NavigationPanel.Row("save.FormationChange")).Target;
                    body.ForceMeshUpdate(true);
                    Assert.GreaterOrEqual(body.rectTransform.rect.height + .1f, body.preferredHeight, body.text);
                    foreach (var record in head.Records)
                        Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + record.OperationId)));
                    Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.Cancel")).interactable);
                    Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.Confirm")).interactable);
                    Unchanged(r, head, files);
                }
                panel.Click(NavigationPanel.Row("save.Cancel"));
                Assert.AreEqual(PlayerNavigationRoute.Team, controller.View.Route); Unchanged(r, head, files);
            }
        }

        [UnityTest]
        public IEnumerator CH1_UI_ResultAndBagHistoryStayCollapsedUntilRequestedAndQueryTheSelectedOperation()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                yield return null; yield return null;
                panel.Click(NavigationPanel.Row("navigation.Team"));
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.front")).value = 0;
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.middle")).value = 1;
                panel.Click("fm.action.party.confirm"); panel.Click(NavigationPanel.Row("save.Confirm"));
                Committed(controller.View);
                var operation = controller.View.Result.OriginalLookup.Record.OperationId;
                var commit = controller.View.Result.OriginalCommitId;
                var head = r.Head; var files = r.Files();
                var older = head.Records.First(x => x.OperationId != operation && NavigationBindings.OperationKey(x.Intent) != null);
                Assert.AreNotEqual(commit, older.CommitId, "Query a historical result, not the result already displayed.");
                Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + operation)));
                Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.Return")).interactable);
                panel.Click(NavigationPanel.Row("save.history.toggle"));
                panel.Click(NavigationPanel.Row("save.operation." + older.OperationId));
                Assert.AreEqual(older.OperationId, controller.View.SelectedOperationId);
                Assert.AreEqual(operation, controller.View.Result.OriginalLookup.Record.OperationId);
                Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + older.OperationId)).isActiveAndEnabled);
                Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.OriginalResult")).interactable);
                controller.Refresh();
                Assert.IsTrue(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + older.OperationId)).isActiveAndEnabled);
                panel.Click(NavigationPanel.Row("save.OriginalResult"));
                Committed(controller.View);
                Assert.AreEqual(older.OperationId, controller.View.Result.OriginalLookup.Record.OperationId);
                Assert.AreEqual(older.CommitId, controller.View.Result.OriginalCommitId);
                Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + operation)),
                    "Changing the displayed result operation must collapse history even on the same route.");
                Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.OriginalResult")));
                Unchanged(r, head, files);

                panel.Click(NavigationPanel.Row("save.history.toggle"));
                panel.Click(NavigationPanel.Row("save.operation." + operation));
                var staleQuery = panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.OriginalResult")).onClick;
                var staleToggle = panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.history.toggle")).onClick;
                using (var rebound = new PlayerNavigationController(r.Player, Budget()))
                {
                    panel.View.Bind(rebound, panel.Localization);
                    Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + operation)),
                        "A new binding must start with collapsed history even for the same result operation.");
                    var reboundView = rebound.View;
                    staleQuery.Invoke(); staleToggle.Invoke();
                    Assert.AreSame(reboundView, rebound.View);
                    Assert.AreEqual(older.OperationId, rebound.View.Result.OriginalLookup.Record.OperationId);
                    Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.OriginalResult")));
                    Unchanged(r, head, files);

                    panel.Click(NavigationPanel.Row("save.history.toggle")); panel.Click(NavigationPanel.Row("save.OriginalResult"));
                    Assert.AreEqual(operation, rebound.View.Result.OriginalLookup.Record.OperationId);
                    Assert.AreEqual(commit, rebound.View.Result.OriginalCommitId);
                    Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + operation)));
                    panel.Click(NavigationPanel.Row("save.history.toggle"));
                    var previousPageQuery = panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.OriginalResult")).onClick;
                    panel.Click(NavigationPanel.Row("save.Return")); panel.Click(NavigationPanel.Row("navigation.Bag"));
                    Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("bag.operation." + operation)));
                    panel.Click(NavigationPanel.Row("bag.history.toggle"));
                    Assert.IsNotNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("bag.operation." + operation)));
                    var bagView = rebound.View;
                    previousPageQuery.Invoke();
                    Assert.AreSame(bagView, rebound.View); Assert.AreEqual(PlayerNavigationRoute.Bag, rebound.View.Route);
                    panel.Click(NavigationPanel.Row("bag.history.toggle"));
                    Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("bag.operation." + operation)));
                    panel.Click(NavigationPanel.Row("bag.history.toggle"));
                    panel.Click(NavigationPanel.Row("bag.operation." + operation));
                    panel.Click(NavigationPanel.Row("navigation.OriginalResult"));
                    Committed(rebound.View);
                    Assert.AreEqual(operation, rebound.View.Result.OriginalLookup.Record.OperationId);
                    Assert.IsNull(panel.Optional<UnityEngine.UI.Button>(NavigationPanel.Row("save.operation." + operation)),
                        "Returning from Bag must not restore the previous page's expanded history.");
                    Unchanged(r, head, files);
                }
            }
        }

        [Test] public void UGUI_COPY_D04_ReasonMappingRequiresDomainAndStableAllowlistedCode()
        {
            Assert.AreEqual("fm.entry.binding_unsupported", NavigationBindings.ReasonKey(NavigationReasonDomain.Entry, "UnsupportedBinding"));
            Assert.AreEqual("fm.common.business_attention", NavigationBindings.ReasonKey(NavigationReasonDomain.Permanent, "UnsupportedBinding"));
            Assert.AreEqual("", NavigationBindings.ReasonKey((NavigationReasonDomain)999, "UnsupportedBinding"));
            Assert.AreEqual("", NavigationBindings.ReasonKey(NavigationReasonDomain.Navigation, "unknown-secret-code"));
            Assert.AreEqual("", NavigationBindings.ReasonKey(NavigationReasonDomain.Notification, "NotificationFailure", committed: false));
            Assert.AreEqual("fm.save_result.notification_failed", NavigationBindings.ReasonKey(NavigationReasonDomain.Notification, "NotificationFailure", committed: true));
            Assert.AreEqual("NOTIFICATION_FAILED", NavigationBindings.ErrorCode("NotificationFailure"));
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                var head = r.Head; var files = r.Files(); var token = controller.View.Token;
                var diagnostic = new CandidateApplicationDiagnostic("InvalidValue", "secret.field", stage: "secret.stage",
                    exceptionType: "secret.Exception", exceptionMessage: "secret exception contents");
                panel.View.Render(ReadModel(controller.View, diagnostic: diagnostic, status: diagnostic.Code));
                foreach (var locale in new[] { LocaleId.En, LocaleId.ZhHans })
                {
                    panel.Localization.SetLocale(locale);
                    panel.AssertVisible("fm.common.business_attention", new KeyValuePair<string, string>("errorCode", "INVALID_INPUT"));
                    panel.AssertNoIdentity(diagnostic.FieldPath, diagnostic.Stage, diagnostic.ExceptionType, diagnostic.ExceptionMessage, diagnostic.Code);
                }
                diagnostic = new CandidateApplicationDiagnostic("unknown-secret-code", "secret.field");
                panel.View.Render(ReadModel(controller.View, diagnostic: diagnostic, status: diagnostic.Code));
                Assert.IsTrue(panel.VisibleTexts.Any(x => x.DiagnosticCode != null));
                panel.AssertNoIdentity(diagnostic.Code, diagnostic.FieldPath);
                Assert.AreSame(token, controller.View.Token); Unchanged(r, head, files);
            }
        }
        [Test] public void UGUI_COPY_CD01_LifecycleRoutingShowsOnlyOwningSurfaceAndHidesInternalFacts()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                var basis = controller.View; var head = r.Head; var files = r.Files();
                foreach (CandidateApplicationPhase phase in Enum.GetValues(typeof(CandidateApplicationPhase)))
                {
                    var recovery = phase == CandidateApplicationPhase.SaveFailed || phase == CandidateApplicationPhase.CommitUnknown ||
                        phase == CandidateApplicationPhase.PendingPreparation || phase == CandidateApplicationPhase.RestoreRequired || phase == CandidateApplicationPhase.RecoveryBlocked;
                    var diagnostic = phase == CandidateApplicationPhase.RestoreRequired ? new CandidateApplicationDiagnostic("RestoreRequired", "Application") :
                        phase == CandidateApplicationPhase.RecoveryBlocked ? new CandidateApplicationDiagnostic("RecoveryBlocked", "Application") : null;
                    var read = ReadState(basis.Read, phase, diagnostic);
                    panel.View.Render(ReadModel(basis, route: recovery ? PlayerNavigationRoute.Recovery : PlayerNavigationRoute.Gate,
                        read: read, diagnostic: diagnostic));
                    Assert.IsNull(panel.Optional<LocalizedTmpText>(NavigationPanel.Row("save.Head")));
                    panel.AssertNoIdentity(head.Header.CommitId, "InitializationReady", "CreationConfirmationRequired", "Disposed", "PendingPreparation", "RecoveryBlocked", "RestoreRequired");
                    if (phase == CandidateApplicationPhase.Disposed)
                        Assert.IsFalse(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("navigation.Back")).gameObject.activeInHierarchy);
                }
                foreach (var kind in new[] { PlayerNavigationTargetKind.CreationRequired, PlayerNavigationTargetKind.BattleSelectionRequested,
                    PlayerNavigationTargetKind.ResumeBattleRequested, PlayerNavigationTargetKind.SettlementRequired, PlayerNavigationTargetKind.RootBackRequested })
                {
                    var host = new PlayerNavigationHostRequest(kind, basis.Context, basis.Read.Application);
                    panel.View.Render(ReadModel(basis, host: host, status: kind.ToString()));
                    panel.AssertNoIdentity(kind.ToString());
                    Assert.IsFalse(panel.VisibleTexts.Any(x => x.DiagnosticCode != null));
                }
                using (var data = new CandidatePermanentTestData())
                {
                    var permanent = new PlayerPermanentView(data.Head, "W", data.Definitions.GetPermanentDefinitions(), null);
                    Assert.AreEqual("Defined", permanent.RecipeAvailability);
                    panel.View.Render(ReadModel(basis, route: PlayerNavigationRoute.CraftList, permanent: permanent));
                    Assert.IsFalse(panel.Find<LocalizedTmpText>(NavigationPanel.Row("crafting.Availability")).gameObject.activeInHierarchy);
                    panel.AssertNoIdentity("Defined", "weapons");
                }
                var duplicate = new CandidateApplicationDiagnostic("ResolutionRequired", "Navigation");
                panel.View.Render(ReadModel(basis, route: PlayerNavigationRoute.Recovery,
                    read: ReadState(basis.Read, CandidateApplicationPhase.Ready, duplicate), status: duplicate.Code, diagnostic: duplicate));
                panel.AssertVisible("fm.save_recovery.blocking_notice");
                Assert.AreSame(basis.Token, controller.View.Token); Unchanged(r, head, files);
            }
        }
        [Test] public void UGUI_COPY_B01_EndConfirmationHasOneSaveAttentionTitle()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                panel.Click(NavigationPanel.Row("navigation.Team")); panel.Click("fm.action.party.confirm");
                r.Storage.Fault = "snapshot-promoted"; panel.Click(NavigationPanel.Row("save.Confirm"));
                var pending = controller.View.Read.Application.PendingOperationId; var head = r.Head; var files = r.Files();
                panel.AssertCaption(NavigationPanel.Row("save.EndReview"), "fm.save_recovery.review_end_button");
                Assert.IsFalse(panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.End")).gameObject.activeInHierarchy);
                panel.Click(NavigationPanel.Row("save.EndReview"));
                Assert.IsTrue(controller.View.Confirmation.IsEndConfirmation);
                panel.AssertVisible("fm.save_recovery.title"); panel.AssertVisible("fm.save_recovery.end_uncommitted_confirm");
                panel.AssertCaption(NavigationPanel.Row("save.End"), "fm.save_recovery.end_uncommitted_button");
                panel.Click(NavigationPanel.Row("navigation.Cancel"));
                Assert.AreEqual(pending, controller.View.Read.Application.PendingOperationId); Unchanged(r, head, files);
                panel.Click(NavigationPanel.Row("save.EndReview")); panel.Click(NavigationPanel.Row("save.End"));
                Assert.IsNull(controller.View.Read.Application.PendingOperationId);
                Assert.IsFalse(r.Head.Records.Any(x => x.OperationId == pending));
            }
        }
        [Test] public void UGUI_COPY_B02_PreferenceSavedRequiresExactCommittedSubtype()
        {
            using (var data = new CandidatePermanentTestData())
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                data.Apply(new CandidatePermanentDraft { Kind = CandidatePermanentKind.Craft, DefinitionId = "weapons", Quantity = 1 });
                var equip = data.Apply(new CandidatePermanentDraft { Kind = CandidatePermanentKind.Equip, CharacterId = "W", DefinitionId = "weapon", Quantity = 2 });
                var other = Saved(data, equip);
                var preference = data.Apply(new CandidatePermanentDraft { Kind = CandidatePermanentKind.SetPreference, CharacterId = "W", DefinitionId = "weapon",
                    Enabled = false, PreferenceRevision = data.Head.Business.Inventory.PreferenceRevision });
                var saved = Saved(data, preference); Assert.IsTrue(NavigationBindings.PreferenceSaved(saved));
                var head = data.Head; var files = CopyFiles(data.Storage.Files);
                panel.View.Render(ReadModel(controller.View, route: PlayerNavigationRoute.CommittedResult, result: saved, status: "Completed"));
                foreach (var locale in new[] { LocaleId.En, LocaleId.ZhHans })
                {
                    panel.Localization.SetLocale(locale);
                    panel.AssertVisible("fm.inventory.preference.saved"); panel.AssertVisible("fm.save_result.title");
                    Assert.IsTrue(FightMatchViewId.Validate(panel.View.transform.root, out var diagnostic), diagnostic);
                    panel.AssertText(NavigationPanel.Row("save.ConfirmedResult"), "fm.save_result.confirmed",
                        new KeyValuePair<string, string>("operationName", panel.Localization.Resolve("fm.operation.set_item_preference", null).Text));
                }
                foreach (var rejected in new[] { other,
                    new CandidateApplicationCallResult("SaveFailed", false, null, saved.OriginalLookup, saved.LookupViewCommitId, saved.View, null, null),
                    new CandidateApplicationCallResult("Completed", true, saved.OriginalCommitId, new CandidateApplicationLookup(), saved.LookupViewCommitId, saved.View, null, null) })
                {
                    Assert.IsFalse(NavigationBindings.PreferenceSaved(rejected));
                    panel.View.Render(ReadModel(controller.View, route: PlayerNavigationRoute.CommittedResult, result: rejected));
                    Assert.AreEqual(0, panel.CountKey("fm.inventory.preference.saved"));
                }
                Assert.AreSame(head, data.Head); SameFiles(files, data.Storage.Files);
            }
        }
        [Test] public void UGUI_COPY_B03_UnsupportedBindingIsEntryOnlyInEntryDomain()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                var head = r.Head; var files = r.Files();
                controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.Preparation,
                    LevelId = "level:ch01-01", LevelVersion = "unpublished", Binding = controller.View.Read.Binding })();
                Assert.AreEqual("Navigation.Level", controller.View.Diagnostic.FieldPath);
                panel.AssertVisible("fm.entry.binding_unsupported");
                var diagnostic = new CandidateApplicationDiagnostic("UnsupportedBinding", "Navigation.PermanentKind");
                panel.View.Render(ReadModel(controller.View, status: diagnostic.Code, diagnostic: diagnostic));
                Assert.AreEqual(0, panel.CountKey("fm.entry.binding_unsupported"));
                panel.AssertVisible("fm.common.business_attention", new KeyValuePair<string, string>("errorCode", "UNSUPPORTED_CONTENT"));
                Assert.AreEqual("", NavigationBindings.ReasonKey((NavigationReasonDomain)999, "UnsupportedBinding", "Navigation.Level"));
                Unchanged(r, head, files);
            }
        }
        [Test] public void UGUI_COPY_B04_ActiveBattleReasonFollowsActualCommandDomain()
        {
            using (var r = new NavigationRig())
            {
                r.Enter(); var head = r.Head; var files = r.Files();
                using (var controller = new PlayerNavigationController(r.Player, Budget()))
                using (var panel = new NavigationPanel(controller))
                {
                    panel.Click(NavigationPanel.Row("navigation.Team"));
                    Assert.IsFalse(panel.Find<UnityEngine.UI.Button>("fm.action.party.confirm").interactable);
                    panel.AssertVisible("fm.party.active_battle.locked");
                    panel.Click(NavigationPanel.Row("navigation.MapAdventure")); panel.Click("fm.action.map.level01");
                    Assert.IsFalse(panel.Find<UnityEngine.UI.Button>("fm.action.entry.enter").interactable);
                    panel.AssertVisible("fm.entry.active_battle.blocked");
                    panel.Click(NavigationPanel.Row("navigation.Bag")); panel.Click(FightMatchViewId.Member("W"));
                    panel.AssertReason(NavigationPanel.Row("equipment.Clear"), "ActiveAttemptConflict");
                    Assert.AreEqual("fm.common.business_attention", NavigationBindings.ReasonKey(NavigationReasonDomain.Migration, "ActiveAttemptConflict"));
                    Unchanged(r, head, files);
                }
                Committed(r.Migrate()); r.Act(PlayerNavigationAction.Return); r.Go(PlayerNavigationTargetKind.Bag); r.SelectWarrior();
                r.Nav.Navigate(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.Detail, PermanentKind = CandidatePermanentKind.Equip }, r.View.Context, Codec());
                var refused = r.Nav.Preview(new PlayerNavigationDraft { Kind = PlayerNavigationDraftKind.Permanent,
                    Permanent = new PlayerPermanentDraft { Kind = CandidatePermanentKind.Equip, CharacterId = "W", Quantity = 0 } }, r.View.Context, Codec());
                Assert.AreEqual("AttemptActive", refused.Status); Assert.AreEqual("Permanent.Equip", refused.Diagnostic.FieldPath);
                head = r.Head; files = r.Files();
                using (var controller = new PlayerNavigationController(r.Player, Budget()))
                using (var panel = new NavigationPanel(controller))
                {
                    Assert.GreaterOrEqual(panel.CountKey("fm.inventory.active_battle.locked"), 1);
                    Assert.AreEqual(0, panel.CountKey("fm.common.business_attention")); Unchanged(r, head, files);
                }
            }
        }
        [Test] public void UGUI_COPY_B05_ReadSideSaveFailedReusesFailureKeyWithStableCode()
        {
            using (var r = new NavigationRig())
            {
                r.Formation(null, "W", null); r.Storage.Fault = "snapshot-promoted"; r.Act(PlayerNavigationAction.Confirm);
                using (var controller = new PlayerNavigationController(r.Player, Budget()))
                using (var panel = new NavigationPanel(controller))
                {
                    var head = r.Head; var files = r.Files(); var basis = controller.View;
                    Assert.AreEqual(CandidateApplicationPhase.SaveFailed, basis.Read.Application.Phase);
                    var readOnly = ReadModel(basis, read: basis.Read, status: "SaveFailed", diagnostic: basis.Read.Diagnostic);
                    Assert.IsNull(readOnly.Result); panel.View.Render(readOnly);
                    panel.AssertVisible("fm.save_recovery.failed", new KeyValuePair<string, string>("errorCode", "SAVE_FAILED"));
                    foreach (var phase in new[] { CandidateApplicationPhase.PendingPreparation, CandidateApplicationPhase.CommitUnknown })
                    {
                        var read = ReadState(basis.Read, phase, pending: basis.Read.Application.PendingOperationId);
                        panel.View.Render(ReadModel(basis, read: read, status: phase == CandidateApplicationPhase.CommitUnknown ? "CommitUnknown" : "ResolutionRequired"));
                        Assert.AreEqual(0, panel.CountKey("fm.save_recovery.failed"));
                    }
                    Unchanged(r, head, files);
                }
            }
        }
        [UnityTest] public IEnumerator CC26_ActualPanelButtonsFollowMapTeamBagAndRealEmptyRecipes()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                yield return null; yield return null; yield return null;
                Assert.IsNotNull(panel.View.GetComponentInParent<Canvas>());
                var head = r.Head; var files = r.Files();
                panel.AssertCaption("fm.action.map.level01", "fm.name.level.ch01_01");
                panel.Click("fm.action.map.level01");
                Assert.AreEqual(PlayerNavigationRoute.Preparation, controller.View.Route);
                var token = controller.View.Token;
                panel.Localization.SetLocale(LocaleId.ZhHans);
                Assert.AreSame(token, controller.View.Token);
                var warrior = panel.Localization.Resolve("fm.name.character.w", null).Text;
                var empty = panel.Localization.Resolve("fm.party.slot.empty", null).Text;
                panel.AssertText(NavigationPanel.Row("preparation.Level"), "fm.entry.level.label",
                    new KeyValuePair<string, string>("levelName", panel.Localization.Resolve("fm.name.level.ch01_01", null).Text));
                panel.AssertText(NavigationPanel.Row("preparation.Party"), "fm.entry.party.label",
                    new KeyValuePair<string, string>("partySummary", string.Join(" / ", warrior, empty, empty)));
                panel.AssertCaption(FightMatchViewId.Member(head.Business.Character.CharacterId), "fm.party.member.level",
                    new KeyValuePair<string, string>("characterName", warrior), new KeyValuePair<string, string>("level", "1"));
                panel.Click(NavigationPanel.Row("navigation.Team"));
                Assert.AreEqual(3, panel.View.GetComponentsInChildren<TMPro.TMP_Dropdown>().Length);
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.front")).value = 0;
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.rear")).value = 1;
                token = controller.View.Token;
                panel.Localization.SetLocale(LocaleId.En);
                Assert.AreSame(token, controller.View.Token);
                Assert.AreEqual(0, panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.front")).value);
                Assert.AreEqual(1, panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.rear")).value);
                warrior = panel.Localization.Resolve("fm.name.character.w", null).Text;
                empty = panel.Localization.Resolve("fm.party.slot.empty", null).Text;
                Assert.AreEqual(warrior, panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.rear")).captionText.text);
                panel.Click("fm.action.party.confirm");
                Assert.AreEqual(PlayerNavigationRoute.Confirmation, controller.View.Route);
                panel.AssertText(NavigationPanel.Row("save.FormationChange"), "fm.party.change_preview.body",
                    new KeyValuePair<string, string>("beforeParty", string.Join(" / ", warrior, empty, empty)),
                    new KeyValuePair<string, string>("afterParty", string.Join(" / ", empty, empty, warrior)));
                token = controller.View.Token;
                panel.Localization.SetLocale(LocaleId.ZhHans);
                Assert.AreSame(token, controller.View.Token);
                warrior = panel.Localization.Resolve("fm.name.character.w", null).Text;
                empty = panel.Localization.Resolve("fm.party.slot.empty", null).Text;
                panel.AssertText(NavigationPanel.Row("save.FormationChange"), "fm.party.change_preview.body",
                    new KeyValuePair<string, string>("beforeParty", string.Join(" / ", warrior, empty, empty)),
                    new KeyValuePair<string, string>("afterParty", string.Join(" / ", empty, empty, warrior)));
                panel.Click(NavigationPanel.Row("navigation.Cancel")); Unchanged(r, head, files);
                panel.Click(NavigationPanel.Row("navigation.Bag"));
                panel.Click(FightMatchViewId.Member(head.Business.Character.CharacterId));
                panel.AssertText(NavigationPanel.Row("inventory.Empty"), "fm.inventory.empty");
                panel.AssertText(NavigationPanel.Row("character.Selected"), "fm.entry.member.selected",
                    new KeyValuePair<string, string>("characterName", warrior));
                panel.Click(NavigationPanel.Row("navigation.CraftList"));
                Assert.AreEqual("NoPublishedDefinition", controller.View.Permanent.RecipeAvailability);
                Assert.AreEqual(panel.Localization.Resolve("fm.crafting.no_recipes", null).Text,
                    panel.Find<LocalizedTmpText>(NavigationPanel.Row("crafting.Availability")).Target.text);
                Assert.IsFalse(panel.View.GetComponentsInChildren<FightMatchViewId>().Any(x => x.Id.StartsWith(NavigationPanel.Row("recipe."), StringComparison.Ordinal)));
                Unchanged(r, head, files);
            }
        }
        [UnityTest] public IEnumerator CC26_ActualFormationButtonsCommitOnceAndOldDetachedButtonCannotSubmit()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            using (var panel = new NavigationPanel(controller))
            {
                yield return null; yield return null; yield return null;
                panel.Click(NavigationPanel.Row("navigation.Team"));
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.front")).value = 0;
                panel.Find<TMPro.TMP_Dropdown>(NavigationPanel.Row("party.slot.middle")).value = 1;
                panel.Click("fm.action.party.confirm");
                var token = controller.View.Token;
                panel.View.Bind(controller, panel.Localization);
                panel.View.Bind(controller, panel.Localization);
                Assert.AreSame(token, controller.View.Token);
                var old = panel.Find<UnityEngine.UI.Button>(NavigationPanel.Row("save.Confirm")); var before = r.Head.Records.Count;
                panel.Click(old); Committed(controller.View);
                var saved = r.Files(); var head = r.Head;
                ExecuteEvents.Execute(old.gameObject, new PointerEventData(panel.EventSystem) {
                    button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                Assert.AreEqual(before + 1, r.Head.Records.Count); Unchanged(r, head, saved);
                panel.Click(NavigationPanel.Row("save.Return")); Assert.AreEqual(PlayerNavigationRoute.MapAdventure, controller.View.Route);
            }
        }
        [Test] public void CC16_ViewAndControllerRebuildRetainPendingAndInvalidateOldCallbackEpoch()
        {
            using (var r = new NavigationRig())
            {
                var controller = new PlayerNavigationController(r.Player, Budget()); var view = new NavigationPanel(controller);
                var pending = r.Formation(null, r.Head.Business.Character.CharacterId, null);
                controller.Refresh(); var confirm = controller.ActionHandler(PlayerNavigationAction.Confirm);
                r.Storage.Fault = "snapshot-promoted"; confirm();
                var original = controller.View.Confirmation.OperationId; var files = r.Files();
                var staleRetry = controller.ActionHandler(PlayerNavigationAction.Retry);
                view.Dispose(); controller.Dispose(); staleRetry(); SameFiles(files, r.Storage.Inner.Files);
                using (var rebuilt = new PlayerNavigationController(r.Player, Budget()))
                using (var element = new NavigationPanel(rebuilt))
                {
                    Assert.AreSame(r.Nav, r.Player.GetNavigationSession());
                    Assert.AreEqual(original, rebuilt.View.Confirmation.OperationId);
                    rebuilt.ActionHandler(PlayerNavigationAction.Retry)(); Committed(rebuilt.View);
                    Assert.AreEqual(original, rebuilt.View.Result.OriginalLookup.Record.OperationId);
                }
            }
        }
        [Test] public void CC05_CC29_HostDispatchAndCapturedTargetsAreImmutableAndSingleUse()
        {
            using (var r = new NavigationRig())
            using (var controller = new PlayerNavigationController(r.Player, Budget()))
            {
                r.Formation(null, null, null); Committed(r.Act(PlayerNavigationAction.Confirm)); r.Act(PlayerNavigationAction.Return);
                r.PreparePage(); controller.Refresh(); var count = 0;
                using (var menu = new NavigationPanel(controller))
                {
                    Assert.AreEqual("NoReadyMember", controller.View.Read.Lifecycle.Enter.Reason);
                    Assert.IsTrue(menu.Find<UnityEngine.UI.Button>("fm.action.entry.enter").interactable);
                }
                controller.HostRequested += _ => count++;
                var target = new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.BattleSelectionRequested };
                var invoke = controller.NavigationHandler(target); target.Kind = PlayerNavigationTargetKind.RootBackRequested;
                var head = r.Head; var files = r.Files(); invoke(); invoke(); controller.Refresh();
                Assert.AreEqual(1, count); Assert.AreEqual(PlayerNavigationTargetKind.BattleSelectionRequested, controller.View.HostRequest.Kind);
                Unchanged(r, head, files);
            }
        }
        [Test] public void CC21_MenuLifetimeDoesNotOwnPlaybackOrItsOriginalToken()
        {
            using (var r = RealRig())
            {
                Is(r.Lifecycle.Submit(EntryRequest(r), Budget()));
                var input = new CandidateBoardInputController(r.Battle, Budget());
                using (var playback = new CandidateBattlePlaybackController(input, r.Battle))
                {
                    var attack = r.Battle.Submit(r.AttackRequest(), Budget()); Is(attack.Application);
                    var token = r.Battle.QueryView().PresentationToken; Assert.IsNotNull(token);
                    var reports = playback.CompletionReports; var starts = playback.Starts;
                    using (var controller = new PlayerNavigationController(r.Session, Budget()))
                    using (var menu = new NavigationPanel(controller))
                    {
                        controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.Bag })();
                        controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.SelectCharacter,
                            CharacterId = controller.View.Read.Roster.Characters[0].CharacterId })();
                        Assert.IsFalse(menu.Find<UnityEngine.UI.Button>(NavigationPanel.Row("equipment.Clear")).interactable);
                        menu.AssertReason(NavigationPanel.Row("equipment.Clear"), "ActiveAttemptConflict");
                        Assert.IsTrue(menu.Find<UnityEngine.UI.Button>(NavigationPanel.Row("navigation.CraftList")).interactable);
                        menu.AssertReason(NavigationPanel.Row("equipment.Preference"), "NoItemEquipped");
                    }
                    Assert.AreSame(token, r.Battle.QueryView().PresentationToken);
                    Assert.AreEqual(reports, playback.CompletionReports); Assert.AreEqual(starts, playback.Starts);
                }
            }
        }
        [Test] public void CC22_SettlementSelectionPreservesReservedOperationAndDoesNotApplyH06()
        {
            using (var r = RealRig())
            {
                Is(r.Lifecycle.Submit(EntryRequest(r), Budget())); r.Win();
                var before = r.Head; var files = CopyFiles(r.Storage.Files);
                using (var controller = new PlayerNavigationController(r.Session, Budget()))
                using (var menu = new NavigationPanel(controller))
                {
                    Assert.AreEqual("SettlementRequired", controller.View.Status);
                    var request = controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.SettlementRequired });
                    var count = 0; controller.HostRequested += _ => count++; request(); request();
                    Assert.AreEqual(1, count); Assert.AreSame(before.Continuation, controller.View.HostRequest.Application.PublishedSnapshot.Continuation);
                    Assert.IsNotNull(menu.Find<UnityEngine.UI.Button>(NavigationPanel.Row("navigation.SettlementRequired")));
                    Assert.AreEqual("SettlementRequired", r.Session.GetNavigationSession().Navigate(new PlayerNavigationTarget {
                        Kind = PlayerNavigationTargetKind.EndConfirmation }, controller.View.Context, Codec()).Status);
                }
                Assert.AreSame(before, r.Head); SameFiles(files, r.Storage.Files);
            }
        }
        [UnityTest] public IEnumerator CC27_QuantityParserRejectsNegativeNoncanonicalAndOversizedWithoutWrites()
        {
            using (var r = new NavigationRig())
            {
                Committed(r.Migrate()); r.Act(PlayerNavigationAction.Return); r.Go(PlayerNavigationTargetKind.Bag); r.SelectWarrior();
                // The first release has no tactical item; this deliberately invalid target must not reach business preview.
                var item = r.Head.Business.Inventory.Definition.Items.First();
                var v = r.View;
                r.Nav.Navigate(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.Detail,
                    PermanentKind = CandidatePermanentKind.Equip, DefinitionId = item.ItemId }, v.Context, Codec());
                using (var controller = new PlayerNavigationController(r.Player, Budget()))
                using (var panel = new NavigationPanel(controller))
                {
                    yield return null; yield return null; yield return null;
                    var head = r.Head; var files = r.Files();
                    var inputError = panel.Find<LocalizedTmpText>(NavigationPanel.Row("permanent.InputError"));
                    Assert.IsFalse(inputError.gameObject.activeInHierarchy);
                    foreach (var value in new[] { "-1", "01", "1.5", new string('9', 4097) })
                    {
                        panel.Find<TMPro.TMP_InputField>(NavigationPanel.Row("permanent.Quantity")).text = value;
                        panel.Click(NavigationPanel.Row("permanent.Preview"));
                        Assert.IsTrue(inputError.gameObject.activeInHierarchy);
                        Assert.IsNotEmpty(panel.Find<LocalizedTmpText>(NavigationPanel.Row("permanent.InputError")).Target.text); Unchanged(r, head, files);
                    }
                }
            }
        }
    }
}
