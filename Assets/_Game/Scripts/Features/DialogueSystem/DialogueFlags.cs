using System.Collections.Generic;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueFlags
    {
        private readonly HashSet<string> _flags = new();

        public IReadOnlyCollection<string> All => _flags;

        public bool Has(string flag)
        {
            return !string.IsNullOrWhiteSpace(flag) && _flags.Contains(flag);
        }

        public void Set(string flag, bool value)
        {
            if (string.IsNullOrWhiteSpace(flag))
            {
                return;
            }

            if (value)
            {
                _flags.Add(flag);
            }
            else
            {
                _flags.Remove(flag);
            }
        }
    }
}
