namespace JetDatabaseReader
{
    // A cell ReadTable couldn't decode and left empty: its row's 0-based position in
    // the returned table, its column, and why, so an import can say which cell it was.
    public sealed record UnreadableField(int Row, string Column, string Reason);
}
