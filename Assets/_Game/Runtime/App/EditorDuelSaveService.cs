#if UNITY_EDITOR
using System;
using Game.Data.Save;

namespace Game.App
{
    internal sealed class EditorDuelSaveService : ISaveService
    {
        public SaveData Current { get; private set; }
        public event Action<SaveData> Saved;

        public SaveLoadResult LoadOrCreate()
        {
            Current = SaveData.CreateNew();
            Current.settings.hasSelectedLanguage = true;
            return new SaveLoadResult(Current, SaveLoadStatus.CreatedNew, "Created a temporary local duel profile.");
        }

        public void Save(SaveData data)
        {
            Current = data;
            Saved?.Invoke(data);
        }

        public void Delete()
        {
            Current = null;
        }
    }
}
#endif
