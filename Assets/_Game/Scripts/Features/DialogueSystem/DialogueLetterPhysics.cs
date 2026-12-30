using System.Collections.Generic;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueLetterPhysics : MonoBehaviour
    {
        private const float MinLetterDiagonal = 0.001f;

        [SerializeField, Required, FoldoutGroup("References")] private DialogueLetter letterPrefab;
        [SerializeField, BoxGroup("Pool"), Range(16, 1024)] private int maxLetters = 300;
        [SerializeField, BoxGroup("Drop")] private float landedLifetime = 1f;
        [SerializeField, BoxGroup("Drop"), FormerlySerializedAs("lifetime")] private float maxLifetime = 4f;
        [SerializeField, BoxGroup("Drop")] private float shrinkDuration = 0.5f;
        [SerializeField, BoxGroup("Drop")] private float scatterSpeed = 0.25f;
        [SerializeField, BoxGroup("Drop")] private float liftSpeed = 0.3f;
        [SerializeField, BoxGroup("Drop")] private float spinSpeed = 3f;

        private readonly List<DialogueLetter> _letters = new();
        private int _nextLetterIndex;

        public void Drop(TMP_Text text)
        {
            var textInfo = text.textInfo;
            var textTransform = text.transform;
            for (int characterIndex = 0; characterIndex < textInfo.characterCount; characterIndex++)
            {
                TMP_CharacterInfo characterInfo = textInfo.characterInfo[characterIndex];
                if (!characterInfo.isVisible)
                {
                    continue;
                }

                TMP_MeshInfo meshInfo = textInfo.meshInfo[characterInfo.materialReferenceIndex];
                Vector3 diagonal = meshInfo.vertices[characterInfo.vertexIndex + 2] - meshInfo.vertices[characterInfo.vertexIndex];
                if (diagonal.sqrMagnitude < MinLetterDiagonal * MinLetterDiagonal)
                {
                    continue;
                }

                Vector3 velocity = Random.insideUnitSphere * scatterSpeed + Vector3.up * liftSpeed;
                Vector3 angularVelocity = Random.insideUnitSphere * spinSpeed;
                AcquireLetter().Launch(meshInfo, characterInfo.vertexIndex, textTransform, velocity, angularVelocity, landedLifetime, maxLifetime, shrinkDuration);
            }
        }

        private DialogueLetter AcquireLetter()
        {
            if (_letters.Count < maxLetters)
            {
                var letter = Instantiate(letterPrefab, transform);
                _letters.Add(letter);
                return letter;
            }

            var reusedLetter = _letters[_nextLetterIndex];
            _nextLetterIndex = (_nextLetterIndex + 1) % _letters.Count;
            return reusedLetter;
        }
    }
}
