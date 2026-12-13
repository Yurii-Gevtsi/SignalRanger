namespace Game.Data.Save
{
    public sealed class SaveMigrationV9ToV10 : ISaveMigration
    {
        public int FromVersion => 9;
        public int ToVersion => 10;
        public void Migrate(SaveData data)
        {
            data.inventory ??= SaveInventoryData.CreateDefault();
            data.inventory.portalGear = new PortalWardrobe();
            data.schemaVersion = ToVersion;
        }
    }
}

