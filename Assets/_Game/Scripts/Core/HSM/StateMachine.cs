using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NightHotel.Core.HSM
{
    public sealed class StateMachine : MonoBehaviour
    {
        private enum OperationType
        {
            Transition,
            EnterSubState,
            ExitSubState
        }

        private readonly struct PendingOperation
        {
            public PendingOperation(OperationType type, State state)
            {
                Type = type;
                State = state;
            }

            public OperationType Type { get; }
            public State State { get; }
        }

        private readonly Queue<PendingOperation> _pendingOperations = new();
        private readonly List<State> _targetPath = new();
        private readonly List<State> _activeStates = new();

        public State CurrentState { get; private set; }
        public bool IsTransitioning { get; private set; }

        public void ChangeState(State targetState)
        {
            if (targetState == null)
            {
                throw new ArgumentNullException(nameof(targetState));
            }

            Enqueue(new PendingOperation(OperationType.Transition, targetState));
        }

        internal void EnqueueSubStateEnter(State subState)
        {
            Enqueue(new PendingOperation(OperationType.EnterSubState, subState));
        }

        internal void EnqueueSubStateExit(State subState)
        {
            Enqueue(new PendingOperation(OperationType.ExitSubState, subState));
        }

        private void Update()
        {
            CollectActiveStates();

            foreach (State state in _activeStates)
            {
                if (!state.IsActive)
                {
                    continue;
                }

                try
                {
                    state.Update();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        private void LateUpdate()
        {
            CollectActiveStates();

            foreach (State state in _activeStates)
            {
                if (!state.IsActive)
                {
                    continue;
                }

                try
                {
                    state.LateUpdate();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        private void Enqueue(PendingOperation operation)
        {
            _pendingOperations.Enqueue(operation);

            if (!IsTransitioning)
            {
                ProcessPendingOperationsAsync(destroyCancellationToken).Forget();
            }
        }

        private async UniTaskVoid ProcessPendingOperationsAsync(CancellationToken cancellationToken)
        {
            IsTransitioning = true;

            try
            {
                while (_pendingOperations.Count > 0)
                {
                    PendingOperation operation = _pendingOperations.Dequeue();

                    try
                    {
                        await ExecuteAsync(operation, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        _pendingOperations.Clear();
                        return;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception, this);
                    }
                }
            }
            finally
            {
                IsTransitioning = false;
            }
        }

        private UniTask ExecuteAsync(PendingOperation operation, CancellationToken cancellationToken)
        {
            return operation.Type switch
            {
                OperationType.Transition => TransitionAsync(operation.State, cancellationToken),
                OperationType.EnterSubState => EnterSubStateAsync(operation.State, cancellationToken),
                OperationType.ExitSubState => ExitSubStateAsync(operation.State, cancellationToken),
                _ => throw new ArgumentOutOfRangeException(nameof(operation), operation.Type, null)
            };
        }

        private async UniTask TransitionAsync(State targetState, CancellationToken cancellationToken)
        {
            _targetPath.Clear();

            for (State state = targetState; state != null; state = state.ParentState)
            {
                if (state.ParentState != null && state.ParentState.HasSubState(state))
                {
                    throw new InvalidOperationException($"Cannot change to {targetState.GetType().Name}: {state.GetType().Name} is a parallel sub-state.");
                }

                _targetPath.Add(state);
            }

            while (CurrentState != null && !_targetPath.Contains(CurrentState))
            {
                State exitingState = CurrentState;

                try
                {
                    await exitingState.ExitAsync(cancellationToken);
                }
                finally
                {
                    CurrentState = exitingState.ParentState;
                }
            }

            int firstEnteringIndex = CurrentState == null ? _targetPath.Count - 1 : _targetPath.IndexOf(CurrentState) - 1;

            for (int i = firstEnteringIndex; i >= 0; i--)
            {
                await _targetPath[i].EnterAsync(this, cancellationToken);
                CurrentState = _targetPath[i];
            }
        }

        private async UniTask EnterSubStateAsync(State subState, CancellationToken cancellationToken)
        {
            State parentState = subState.ParentState;

            if (parentState.IsActive && parentState.HasSubState(subState) && !subState.IsActive)
            {
                await subState.EnterAsync(this, cancellationToken);
            }
        }

        private async UniTask ExitSubStateAsync(State subState, CancellationToken cancellationToken)
        {
            try
            {
                if (subState.IsActive)
                {
                    await subState.ExitAsync(cancellationToken);
                }
            }
            finally
            {
                subState.ParentState.RemoveSubStateImmediate(subState);
            }
        }

        private void CollectActiveStates()
        {
            _activeStates.Clear();

            if (CurrentState != null)
            {
                CollectFromRoot(CurrentState);
            }
        }

        private void CollectFromRoot(State chainState)
        {
            if (chainState.ParentState != null)
            {
                CollectFromRoot(chainState.ParentState);
            }

            CollectWithSubStates(chainState);
        }

        private void CollectWithSubStates(State state)
        {
            if (!state.IsActive)
            {
                return;
            }

            _activeStates.Add(state);

            IReadOnlyList<State> subStates = state.SubStates;

            for (int i = 0; i < subStates.Count; i++)
            {
                CollectWithSubStates(subStates[i]);
            }
        }
    }
}
