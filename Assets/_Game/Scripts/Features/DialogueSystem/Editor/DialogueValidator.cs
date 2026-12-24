using System.Collections.Generic;
using System.Linq;
using NightHotel.GameData.DialogueSystem;
using NightHotel.GameData.DialogueSystem.Nodes;
using UnityEngine;
using UnityEngine.Localization;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public sealed class DialogueValidator
    {
        private readonly HashSet<DialogueCharacter> _speakers = new();
        private readonly HashSet<string> _anchorIds = new();
        private readonly bool _hasPresenter;

        public DialogueValidator()
        {
            foreach (var presenter in Object.FindObjectsByType<DialoguePresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                _hasPresenter = true;
                _speakers.UnionWith(presenter.Speakers.Where(speaker => speaker.Character && speaker.Anchor).Select(speaker => speaker.Character));
                _anchorIds.UnionWith(presenter.Anchors.Where(anchor => !string.IsNullOrWhiteSpace(anchor.Id) && anchor.Anchor).Select(anchor => anchor.Id));
            }
        }

        public void ShowWarnings(IReadOnlyDictionary<string, DialogueNodeView> nodeViews)
        {
            var reachableIds = FindReachableIds(nodeViews);
            foreach (var nodeView in nodeViews.Values)
            {
                var warnings = Validate(nodeView.NodeProperty.managedReferenceValue);
                if (!nodeView.IsStart && !reachableIds.Contains(nodeView.NodeId))
                {
                    warnings.Insert(0, "Not connected to Start.");
                }

                nodeView.ShowWarnings(warnings);
            }
        }

        private List<string> Validate(object node)
        {
            var warnings = new List<string>();
            switch (node)
            {
                case DialogueLineNode line:
                    AddEmptyTextWarning(warnings, line.Text, "Text is empty.");
                    if (_hasPresenter && line.Speaker && !_speakers.Contains(line.Speaker))
                    {
                        warnings.Add($"{line.Speaker.name} has no speaker anchor in the open scene.");
                    }

                    AddAnchorWarning(warnings, line.Anchor);
                    break;
                case DialogueChoiceNode choice:
                    AddEmptyTextWarning(warnings, choice.PrimaryText, "Primary option text is empty.");
                    for (int optionIndex = 0; optionIndex < choice.Options.Count; optionIndex++)
                    {
                        AddEmptyTextWarning(warnings, choice.Options[optionIndex].Text, $"Optional option {optionIndex + 1} text is empty.");
                    }

                    AddAnchorWarning(warnings, choice.Anchor);
                    break;
                case DialogueSetFlagNode setFlag when string.IsNullOrWhiteSpace(setFlag.Flag):
                    warnings.Add("Flag name is empty.");
                    break;
                case DialogueBranchNode branch when string.IsNullOrWhiteSpace(branch.Flag):
                    warnings.Add("Flag name is empty.");
                    break;
                case DialogueEventNode eventNode when !eventNode.GameTag:
                    warnings.Add("Event tag is missing.");
                    break;
            }

            return warnings;
        }

        private static HashSet<string> FindReachableIds(IReadOnlyDictionary<string, DialogueNodeView> nodeViews)
        {
            var reachableIds = new HashSet<string>();
            var pendingViews = new Stack<DialogueNodeView>(nodeViews.Values.Where(nodeView => nodeView.IsStart));
            while (pendingViews.Count > 0)
            {
                var nodeView = pendingViews.Pop();
                if (!reachableIds.Add(nodeView.NodeId))
                {
                    continue;
                }

                foreach (var outputPort in nodeView.OutputPorts)
                {
                    if (nodeViews.TryGetValue(nodeView.GetConnectedNodeId(outputPort), out var targetView))
                    {
                        pendingViews.Push(targetView);
                    }
                }
            }

            return reachableIds;
        }

        private static void AddEmptyTextWarning(List<string> warnings, LocalizedString text, string warning)
        {
            if (string.IsNullOrWhiteSpace(DialogueLocalization.GetText(text)))
            {
                warnings.Add(warning);
            }
        }

        private void AddAnchorWarning(List<string> warnings, string anchorId)
        {
            if (_hasPresenter && !string.IsNullOrWhiteSpace(anchorId) && !_anchorIds.Contains(anchorId))
            {
                warnings.Add($"Anchor '{anchorId}' is not set up in the open scene.");
            }
        }
    }
}
