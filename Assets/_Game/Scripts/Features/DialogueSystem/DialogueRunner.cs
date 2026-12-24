using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.GameData.DialogueSystem;
using NightHotel.GameData.DialogueSystem.Nodes;
using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueRunner : MonoBehaviour
    {
        private sealed class ChoiceVisit
        {
            public DialogueChoiceNode Node { get; }
            public HashSet<int> UsedOptions { get; } = new();

            public ChoiceVisit(DialogueChoiceNode node)
            {
                Node = node;
            }
        }

        private const int MaxInstantSteps = 1000;

        [SerializeField, Required, FoldoutGroup("References")] private DialoguePresenter presenter;
        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;

        public bool IsPlaying => _playLock.CurrentCount == 0;
        public DialoguePresenter Presenter => presenter;

        private readonly SemaphoreSlim _playLock = new(1, 1);
        private DialogueFlags _flags;

        [Inject]
        public void Construct(DialogueFlags flags)
        {
            _flags = flags;
        }

        public async UniTask PlayAsync(Dialogue dialogue, CancellationToken cancellationToken)
        {
            Debug.Assert(dialogue, "Dialogue is missing.", this);
            await _playLock.WaitAsync(cancellationToken);
            try
            {
                await RunAsync(dialogue, cancellationToken);
            }
            finally
            {
                presenter.EndConversation();
                _playLock.Release();
            }
        }

        private async UniTask RunAsync(Dialogue dialogue, CancellationToken cancellationToken)
        {
            var startNode = dialogue.FindStart();
            if (startNode == null)
            {
                Debug.LogError($"Dialogue {dialogue.name} has no start node.", dialogue);
                return;
            }

            var choiceVisits = new List<ChoiceVisit>();
            var node = dialogue.FindNode(startNode.Next);
            int instantSteps = 0;
            while (true)
            {
                if (node == null)
                {
                    if (choiceVisits.Count == 0)
                    {
                        return;
                    }

                    node = choiceVisits[^1].Node;
                }

                if (++instantSteps > MaxInstantSteps)
                {
                    Debug.LogError($"Dialogue {dialogue.name} loops without lines or choices.", dialogue);
                    return;
                }

                switch (node)
                {
                    case DialogueLineNode line:
                        await presenter.ShowLineAsync(line, cancellationToken);
                        instantSteps = 0;
                        node = dialogue.FindNode(line.Next);
                        break;
                    case DialogueChoiceNode choice:
                        node = dialogue.FindNode(await ChooseAsync(choice, choiceVisits, cancellationToken));
                        instantSteps = 0;
                        break;
                    case DialogueSetFlagNode setFlag:
                        _flags.Set(setFlag.Flag, setFlag.Value);
                        node = dialogue.FindNode(setFlag.Next);
                        break;
                    case DialogueBranchNode branch:
                        node = dialogue.FindNode(_flags.Has(branch.Flag) ? branch.TrueNext : branch.FalseNext);
                        break;
                    case DialogueEventNode eventNode:
                        if (eventNode.GameTag)
                        {
                            eventBus.Raise(eventNode.GameTag);
                        }

                        node = dialogue.FindNode(eventNode.Next);
                        break;
                    default:
                        Debug.LogError($"Dialogue {dialogue.name} has an unsupported node {node.GetType().Name}.", dialogue);
                        return;
                }
            }
        }

        private async UniTask<string> ChooseAsync(DialogueChoiceNode choice, List<ChoiceVisit> choiceVisits, CancellationToken cancellationToken)
        {
            int visitIndex = choiceVisits.FindIndex(visit => visit.Node == choice);
            if (visitIndex >= 0)
            {
                choiceVisits.RemoveRange(visitIndex + 1, choiceVisits.Count - visitIndex - 1);
            }
            else
            {
                choiceVisits.Add(new ChoiceVisit(choice));
                visitIndex = choiceVisits.Count - 1;
            }

            var choiceVisit = choiceVisits[visitIndex];
            var availableOptions = new List<int>();
            for (int optionIndex = 0; optionIndex < choice.Options.Count; optionIndex++)
            {
                if (!choiceVisit.UsedOptions.Contains(optionIndex))
                {
                    availableOptions.Add(optionIndex);
                }
            }

            int chosenOption = await presenter.ChooseAsync(choice, availableOptions, cancellationToken);
            if (chosenOption == DialogueChoiceGroup.PrimaryChoice)
            {
                choiceVisits.RemoveAt(visitIndex);
                return choice.PrimaryNext;
            }

            choiceVisit.UsedOptions.Add(chosenOption);
            return choice.Options[chosenOption].Next;
        }
    }
}
