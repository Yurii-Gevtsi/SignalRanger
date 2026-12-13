namespace Game.Data.Save
{
    public sealed class SaveMigrationV10ToV11 : ISaveMigration
    {
        public int FromVersion => 10;
        public int ToVersion => 11;

        public void Migrate(SaveData data)
        {
            var wardrobe = data.inventory?.portalGear;
            if (wardrobe != null)
            {
                // The wardrobe consumes all retired receipts together after schema migration.
                var previous = wardrobe.equipped;
                if (previous != null && previous.Length >= 6)
                    wardrobe.equipped = new[] { previous[0], previous[2], previous[3], previous[4], previous[5] };
            }
            data.schemaVersion = ToVersion;
        }
    }
}
