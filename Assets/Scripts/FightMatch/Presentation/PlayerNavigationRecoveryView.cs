using System;
using System.Collections.Generic;
using System.Linq;
using FightMatch.Application;
using FightMatch.Core;
using UnityEngine;
using NavigationView = FightMatch.Application.PlayerNavigationView;

namespace FightMatch.Presentation
{
    public sealed class PlayerNavigationRecoveryView : MonoBehaviour, IDisposable
    {
        [SerializeField] private GameObject confirmationRoot;
        [SerializeField] private GameObject recoveryRoot;
        [SerializeField] private RectTransform confirmationBody, confirmationChoices, confirmationActions, confirmationDangerActions;
        [SerializeField] private RectTransform recoveryBody, recoveryChoices, recoverySafeActions, recoveryDangerActions;
        [SerializeField] private LocalizedTmpText confirmationTitle, recoveryTitle, confirmationStatus, recoveryStatus;
        [SerializeField] private UnityEngine.UI.Button confirmButton;
        [SerializeField] private UnityEngine.UI.Button endButton;
        [SerializeField] private UnityEngine.UI.Button returnButton;
        [SerializeField] private UnityEngine.UI.Button resumeObservedButton;
        [SerializeField] private UnityEngine.UI.Button retryButton;
        [SerializeField] private UnityEngine.UI.Button resolveButton;
        [SerializeField] private UnityEngine.UI.Button refreshButton;
        [SerializeField] private UnityEngine.UI.Button endReviewButton;
        [SerializeField] private UnityEngine.UI.Button buttonTemplate;
        [SerializeField] private LocalizedTmpText textTemplate;
        private readonly NavigationBindings bindings = new NavigationBindings();
        private PlayerNavigationController controller;
        private LocalizationService localization;
        private int generation;
        private bool operationHistoryExpanded, scrollResetPending;
        private PlayerNavigationRoute? displayedRoute;
        private string displayedOperation, displayedCandidate;
        private long? displayedConfirmationRevision;

        internal void Bind(PlayerNavigationController navigation, LocalizationService service)
        {
            Unbind();
            controller = navigation ?? throw new ArgumentNullException(nameof(navigation));
            localization = service ?? throw new ArgumentNullException(nameof(service));
            if (confirmationRoot == null || recoveryRoot == null || confirmationBody == null || confirmationChoices == null ||
                confirmationActions == null || confirmationDangerActions == null || recoveryBody == null || recoveryChoices == null ||
                recoverySafeActions == null || recoveryDangerActions == null || confirmationTitle == null || recoveryTitle == null ||
                confirmationStatus == null || recoveryStatus == null)
                throw new InvalidOperationException("Recovery panel bindings are incomplete.");
            localization.LocaleChanged += OnLocaleChanged;
            generation++;
        }
        private void OnLocaleChanged(LocaleId locale) { scrollResetPending = true; }
        internal void ClearBindings() { bindings.Dispose(); }
        private void Action(NavigationView view, UnityEngine.UI.Button button, PlayerNavigationAction action, string key)
        {
            var currentGeneration = generation;
            var intent = controller.ActionHandler(action);
            bindings.Button(button, localization, key, () => { if (currentGeneration == generation) intent(); }, view.ReasonFor(action),
                reasonDomain: NavigationReasonDomain.Recovery);
        }
        private void Row(Transform parent, string identity, string key, params KeyValuePair<string, string>[] args)
        { bindings.Row(textTemplate, parent, FightMatchViewId.Row(identity), localization, key, args); }
        internal void Render(NavigationView view)
        {
            // Confirmation is a fresh read-model wrapper even when only the selected history row changes.
            var operation = view.Route == PlayerNavigationRoute.CommittedResult ? view.Result?.OriginalLookup?.Record?.OperationId :
                view.Read?.Application.PendingOperationId ?? view.Confirmation?.OperationId;
            var candidate = view.Route == PlayerNavigationRoute.Recovery ? view.SelectedCommitId : null;
            long? confirmationRevision = view.Route == PlayerNavigationRoute.Confirmation ? view.Context.Revision : (long?)null;
            if (displayedRoute != view.Route || displayedOperation != operation || displayedCandidate != candidate ||
                displayedConfirmationRevision != confirmationRevision)
            {
                operationHistoryExpanded = false; scrollResetPending = true;
                displayedRoute = view.Route; displayedOperation = operation; displayedCandidate = candidate;
                displayedConfirmationRevision = confirmationRevision;
            }
            bindings.Dispose();
            confirmationRoot.SetActive(false); recoveryRoot.SetActive(false);
            foreach (var button in new[] { confirmButton, endButton, returnButton, resumeObservedButton, retryButton,
                resolveButton, refreshButton, endReviewButton }) button.gameObject.SetActive(false);
            if (controller == null || view.Read?.Application.Phase == CandidateApplicationPhase.Disposed || view.Route != PlayerNavigationRoute.Confirmation &&
                view.Route != PlayerNavigationRoute.Recovery && view.Route != PlayerNavigationRoute.CommittedResult) return;
            var confirmation = view.Route == PlayerNavigationRoute.Confirmation;
            var parent = confirmation ? confirmationBody : recoveryBody;
            var choices = confirmation ? confirmationChoices : recoveryChoices;
            var title = confirmation ? confirmationTitle : recoveryTitle;
            var status = confirmation ? confirmationStatus : recoveryStatus;
            var app = view.Read?.Application;
            var value = view.Confirmation;
            var permanentKey = value?.Quote == null ? null : NavigationBindings.OperationKey(CandidateApplicationKind.PermanentRequest,
                value.Quote.Kind, value.Quote.Kind == CandidatePermanentKind.Equip && value.Quote.DefinitionId == null);
            var verified = view.Route == PlayerNavigationRoute.CommittedResult && NavigationBindings.VerifiedResult(view.Result);
            var titleKey = verified ? "fm.save_result.title" : view.Route == PlayerNavigationRoute.Recovery || value?.IsEndConfirmation == true ? "fm.save_recovery.title" :
                value?.Kind == PlayerNavigationDraftKind.Formation ? "fm.party.change_preview.title" :
                value?.Kind == PlayerNavigationDraftKind.Migration ? "fm.profile.data_upgrade.title" :
                permanentKey == null ? null : "fm.inventory.change_preview.title";
            title.gameObject.SetActive(titleKey != null);
            if (titleKey == "fm.inventory.change_preview.title")
                bindings.DynamicText(title, localization, titleKey, () => new[] {
                    NavigationBindings.Arg("operationName", NavigationBindings.Resolve(localization, permanentKey)) });
            else if (titleKey != null) bindings.Text(title, localization, titleKey);
            bindings.States(status, textTemplate, parent, localization, view, "save");
            // Published head identity is never a player row (N-P02).
            var operationKey = PendingOperationKey(view);
            if (app?.PendingOperationId != null && operationKey != null)
            {
                bindings.DynamicRow(textTemplate, parent, FightMatchViewId.Row("save.Pending"), localization,
                    "fm.save_recovery.operation_summary", () => new[] {
                        NavigationBindings.Arg("operationName", NavigationBindings.Resolve(localization, operationKey)) });
            }
            if (confirmation)
            {
                if (value?.IsEndConfirmation == true)
                {
                    Row(parent, "save.EndConfirmation", "fm.save_recovery.end_uncommitted_confirm");
                    if (view.ReasonFor(PlayerNavigationAction.End) == null)
                        Action(view, endButton, PlayerNavigationAction.End, "fm.save_recovery.end_uncommitted_button");
                }
                else if (value != null)
                {
                    PlayerPermanentDetailView.Quote(bindings, textTemplate, parent, localization, value.Quote, view.Read.Head.Business.Roster);
                    if (value.Quote?.Kind == CandidatePermanentKind.ConfirmTeachingExplanation)
                        Row(parent, "save.TeachingExplanation", view.Read.Chapter?.FindTeaching(value.Quote.DefinitionId)?.ExplanationTextKey ?? "");
                    if (value.Kind == PlayerNavigationDraftKind.Formation)
                        bindings.DynamicRow(textTemplate, parent, FightMatchViewId.Row("save.FormationChange"), localization,
                            "fm.party.change_preview.body", () => new[] {
                                NavigationBindings.Arg("beforeParty", NavigationBindings.Party(localization, view.Read.Head.Business.Roster, view.Read.Roster.Slots)),
                                NavigationBindings.Arg("afterParty", NavigationBindings.Party(localization, view.Read.Head.Business.Roster, value.Slots)) });
                    if (value.Kind == PlayerNavigationDraftKind.Migration) Row(parent, "save.Migration", "fm.profile.data_upgrade.body");
                    Action(view, confirmButton, PlayerNavigationAction.Confirm, value.Kind == PlayerNavigationDraftKind.Formation ?
                        "fm.party.change.confirm_button" : "fm.common.action.confirm");
                }
                bindings.CloneButton(buttonTemplate, confirmationActions, FightMatchViewId.Row("save.Cancel"), localization,
                    "fm.common.action.cancel", controller.ActionHandler(PlayerNavigationAction.Cancel), view.ReasonFor(PlayerNavigationAction.Cancel),
                    NavigationBindings.ReasonKey(NavigationReasonDomain.Recovery, view.ReasonFor(PlayerNavigationAction.Cancel)));
            }
            else if (view.Route == PlayerNavigationRoute.CommittedResult)
            {
                if (verified)
                {
                    var savedKey = NavigationBindings.OperationKey(view.Result.OriginalLookup.Record.Intent);
                    if (savedKey != null)
                        bindings.DynamicRow(textTemplate, parent, FightMatchViewId.Row("save.ConfirmedResult"), localization,
                            "fm.save_result.confirmed", () => new[] {
                                NavigationBindings.Arg("operationName", NavigationBindings.Resolve(localization, savedKey)) });
                    var savedQuote = view.Result.OriginalLookup.Record.Intent.GetPermanent();
                    if (savedQuote?.Kind == CandidatePermanentKind.BeginTeachingGift && savedQuote.Outputs.Count == 1)
                        bindings.DynamicRow(textTemplate, parent, FightMatchViewId.Row("save.TeachingGift"), localization,
                            "fm.teaching.taunt.gift_received", () => new[] {
                                NavigationBindings.Arg("itemName", NavigationBindings.Resolve(localization, NavigationBindings.ItemKey(savedQuote.Outputs[0].ItemId))),
                                NavigationBindings.Arg("amount", savedQuote.Outputs[0].Quantity) });
                    if (savedQuote?.Kind == CandidatePermanentKind.LearnSkill)
                        bindings.DynamicRow(textTemplate, parent, FightMatchViewId.Row("save.TeachingLearned"), localization,
                            "fm.teaching.taunt.learned", () => new[] {
                                NavigationBindings.Arg("characterName", NavigationBindings.Resolve(localization,
                                    BattleText.CharacterKey(savedQuote.ClassId, view.Result.View.PublishedSnapshot.Business.Roster.Find(savedQuote.CharacterId)?.Definition.ClassKind ?? (CharacterClassKind)0))) });
                    if (NavigationBindings.PreferenceSaved(view.Result)) Row(parent, "save.Preference", "fm.inventory.preference.saved");
                }
                Action(view, returnButton, PlayerNavigationAction.Return, "fm.common.action.back");
            }
            else
            {
                var candidates = (app?.ObservedCandidateCommitIds ?? Array.Empty<string>()).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                for (var i = 0; i < candidates.Length; i++)
                {
                    var commit = candidates[i]; var number = i + 1;
                    bindings.CloneButton(buttonTemplate, choices, FightMatchViewId.Row("save.candidate." + commit), localization, "fm.save_recovery.candidate_row",
                        controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.ObservedCandidate, CommitId = commit }),
                        captionArgs: () => new[] { NavigationBindings.Arg("candidateNumber", number) });
                }
                Action(view, resumeObservedButton, PlayerNavigationAction.ResumeObserved, "fm.save_recovery.continue_candidate_button");
                Action(view, retryButton, PlayerNavigationAction.Retry, "fm.save_recovery.retry_button");
                Action(view, resolveButton, PlayerNavigationAction.Resolve, "fm.save_recovery.confirm_result_button");
                Action(view, refreshButton, PlayerNavigationAction.Refresh, "fm.save_recovery.refresh_button");
                bindings.Button(endReviewButton, localization, "fm.save_recovery.review_end_button", controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.EndConfirmation }));
            }
            if (!confirmation && app?.IsPublishedHeadVerified == true)
            {
                bindings.CloneButton(buttonTemplate, choices, FightMatchViewId.Row("save.history.toggle"), localization,
                    operationHistoryExpanded ? "fm.common.action.close" : "fm.history.title", () => {
                        operationHistoryExpanded = !operationHistoryExpanded; scrollResetPending = true; Render(controller.View);
                    });
                if (operationHistoryExpanded)
                {
                    foreach (var record in app.PublishedSnapshot.Records)
                    {
                        var recordKey = NavigationBindings.OperationKey(record.Intent);
                        if (recordKey == null) continue;
                        bindings.CloneButton(buttonTemplate, choices, FightMatchViewId.Row("save.operation." + record.OperationId), localization,
                            recordKey,
                            controller.NavigationHandler(new PlayerNavigationTarget { Kind = PlayerNavigationTargetKind.OriginalOperation, OperationId = record.OperationId }));
                    }
                    var currentGeneration = generation;
                    var intent = controller.ActionHandler(PlayerNavigationAction.SelectOriginalOperation);
                    bindings.CloneButton(buttonTemplate, choices, FightMatchViewId.Row("save.OriginalResult"), localization,
                        "fm.save_recovery.lookup_button", () => { if (currentGeneration == generation) intent(); },
                        view.ReasonFor(PlayerNavigationAction.SelectOriginalOperation),
                        NavigationBindings.ReasonKey(NavigationReasonDomain.Recovery, view.ReasonFor(PlayerNavigationAction.SelectOriginalOperation)));
                }
            }
            foreach (var text in parent.GetComponentsInChildren<LocalizedTmpText>(true))
            {
                var element = text.GetComponent<UnityEngine.UI.LayoutElement>();
                if (element != null) { element.minHeight = 0; element.preferredHeight = -1; }
                if (text.Target != null) text.Target.alignment = TMPro.TextAlignmentOptions.TopLeft;
            }
            (confirmation ? confirmationRoot : recoveryRoot).SetActive(true);
        }
        private void LateUpdate()
        {
            if (!scrollResetPending || controller == null) return;
            var root = confirmationRoot.activeInHierarchy ? confirmationRoot : recoveryRoot.activeInHierarchy ? recoveryRoot : null;
            if (root == null) return;
            Canvas.ForceUpdateCanvases();
            var scroll = root.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            if (scroll == null || scroll.viewport == null || scroll.viewport.rect.height <= 0) return;
            scroll.StopMovement(); scroll.verticalNormalizedPosition = 1; scrollResetPending = false;
        }
        internal static string PendingOperationKey(NavigationView view)
        {
            var pending = view.Read?.Application.PendingOperationId;
            var value = view.Confirmation;
            if (pending == null || value?.OperationId != pending) return null;
            return NavigationBindings.OperationKey(value.OriginalKind, value.OriginalPermanentKind, value.OriginalClearsEquipment);
        }
        public void Unbind()
        {
            generation++;
            if (localization != null) localization.LocaleChanged -= OnLocaleChanged;
            operationHistoryExpanded = false; scrollResetPending = false; displayedRoute = null;
            displayedOperation = displayedCandidate = null; displayedConfirmationRevision = null;
            bindings.Dispose();
            controller = null; localization = null;
            if (confirmationRoot != null) confirmationRoot.SetActive(false);
            if (recoveryRoot != null) recoveryRoot.SetActive(false);
        }
        public void Dispose() { Unbind(); }
        private void OnDestroy() { Unbind(); }
    }
}
