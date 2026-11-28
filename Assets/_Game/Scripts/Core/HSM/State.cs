using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace NightHotel.Core.HSM
{
    public abstract class State
    {
        private readonly List<State> _subStates = new();
        private StateMachine _stateMachine;

        protected State()
        {
        }

        private protected State(State parentState)
        {
            ParentState = parentState ?? throw new ArgumentNullException(nameof(parentState));
        }

        public State ParentState { get; }
        public bool IsActive { get; private set; }
        public IReadOnlyList<State> SubStates => _subStates;

        internal bool HasSubState(State subState)
        {
            return _subStates.Contains(subState);
        }

        internal void RemoveSubStateImmediate(State subState)
        {
            _subStates.Remove(subState);
        }

        internal async UniTask EnterAsync(StateMachine stateMachine, CancellationToken cancellationToken)
        {
            _stateMachine = stateMachine;
            await OnEnterAsync(cancellationToken);
            IsActive = true;

            for (int i = 0; i < _subStates.Count; i++)
            {
                if (!_subStates[i].IsActive)
                {
                    await _subStates[i].EnterAsync(stateMachine, cancellationToken);
                }
            }
        }

        internal async UniTask ExitAsync(CancellationToken cancellationToken)
        {
            try
            {
                for (int i = _subStates.Count - 1; i >= 0; i--)
                {
                    if (_subStates[i].IsActive)
                    {
                        await _subStates[i].ExitAsync(cancellationToken);
                    }
                }

                await OnExitAsync(cancellationToken);
            }
            finally
            {
                IsActive = false;
            }
        }

        internal void Update()
        {
            OnUpdate();
        }

        internal void LateUpdate()
        {
            OnLateUpdate();
        }

        protected void AddSubState(State subState)
        {
            if (subState == null)
            {
                throw new ArgumentNullException(nameof(subState));
            }

            if (subState.ParentState != this)
            {
                throw new ArgumentException($"{subState.GetType().Name} is not declared as a child of {GetType().Name}.", nameof(subState));
            }

            if (_subStates.Contains(subState))
            {
                throw new InvalidOperationException($"{subState.GetType().Name} is already a sub-state of {GetType().Name}.");
            }

            if (subState.IsActive)
            {
                throw new InvalidOperationException($"{subState.GetType().Name} is already active.");
            }

            _subStates.Add(subState);

            if (IsActive)
            {
                _stateMachine.EnqueueSubStateEnter(subState);
            }
        }

        protected void RemoveSubState(State subState)
        {
            if (!_subStates.Contains(subState))
            {
                throw new InvalidOperationException($"{subState?.GetType().Name} is not a sub-state of {GetType().Name}.");
            }

            if (subState.IsActive)
            {
                _stateMachine.EnqueueSubStateExit(subState);
            }
            else
            {
                _subStates.Remove(subState);
            }
        }

        protected virtual UniTask OnEnterAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected virtual UniTask OnExitAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected virtual void OnUpdate()
        {
        }

        protected virtual void OnLateUpdate()
        {
        }
    }

    public abstract class State<TParent> : State where TParent : State
    {
        protected State(TParent parent) : base(parent)
        {
            Parent = parent;
        }

        public TParent Parent { get; }
    }
}
