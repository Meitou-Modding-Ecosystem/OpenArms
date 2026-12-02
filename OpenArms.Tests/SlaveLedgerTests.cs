using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The slavery framework's ledger: who it tracks, how time moves obedience and hope, escapes, freeing and saving.
/// </summary>
public sealed class SlaveLedgerTests
{
    /// <summary>
    /// A player character enslaved, and a slave the player owns.
    /// </summary>
    static readonly SlaveSeen Player = new(1, Bond.PlayerIsSlave, false), Owned = new(2, Bond.OwnedByPlayer, false);

    [Fact]
    public void A_new_slave_starts_with_the_starting_numbers_and_is_announced()
    {
        var ledger = new SlaveLedger();
        var announced = new List<ulong>();
        ledger.Enslaved += (id, _) => announced.Add(id);

        ledger.Step(10, [Player, Owned]);

        Assert.Equal([1UL, 2UL], announced);
        var record = ledger.Find(1)!;
        Assert.Equal((Bond.PlayerIsSlave, 10.0, 0.0), (record.Bond, record.Since, record.Hours));
        Assert.Equal((SlaveLedger.StartObedience, SlaveLedger.StartHope), (record.Obedience, record.Hope));
    }

    [Fact]
    public void Time_enslaved_raises_obedience_and_wears_hope_down_within_bounds()
    {
        var ledger = new SlaveLedger();
        ledger.Step(0, [Player]);
        ledger.Step(10, [Player]);

        var record = ledger.Find(1)!;
        Assert.Equal(10, record.Hours);
        Assert.Equal(SlaveLedger.StartObedience + 10 * SlaveLedger.ObediencePerHour, record.Obedience);
        Assert.Equal(SlaveLedger.StartHope - 10 * SlaveLedger.HopePerHour, record.Hope);

        ledger.Step(1000, [Player]);
        Assert.Equal((100.0, 0.0), (record.Obedience, record.Hope));
    }

    [Fact]
    public void Each_run_is_counted_once()
    {
        var ledger = new SlaveLedger();
        int runs = 0;
        ledger.Escaped += (_, _) => runs++;

        ledger.Step(0, [Player]);
        ledger.Step(1, [Player with { Escaping = true }]);
        ledger.Step(2, [Player with { Escaping = true }]);
        ledger.Step(3, [Player]);
        ledger.Step(4, [Player with { Escaping = true }]);

        Assert.Equal(2, runs);
        Assert.Equal(2, ledger.Find(1)!.Escapes);
    }

    [Fact]
    public void A_slave_no_longer_seen_is_freed_and_dropped()
    {
        var ledger = new SlaveLedger();
        var freed = new List<ulong>();
        ledger.Freed += (id, _) => freed.Add(id);

        ledger.Step(0, [Player, Owned]);
        ledger.Step(1, [Owned]);

        Assert.Equal([1UL], freed);
        Assert.Null(ledger.Find(1));
        Assert.NotNull(ledger.Find(2));
    }

    [Fact]
    public void Adjusting_moves_the_numbers_within_bounds_and_only_for_a_known_slave()
    {
        var ledger = new SlaveLedger();
        ledger.Step(0, [Owned]);

        Assert.True(ledger.Adjust(2, obedience: 500, hope: -500));
        Assert.Equal((100.0, 0.0), (ledger.Find(2)!.Obedience, ledger.Find(2)!.Hope));
        Assert.False(ledger.Adjust(99, 1, 1));
    }

    [Fact]
    public void A_saved_ledger_reads_back_whole_and_keeps_counting_from_its_hour()
    {
        var ledger = new SlaveLedger();
        ledger.Step(5, [Player, Owned]);
        ledger.Step(7, [Player with { Escaping = true }, Owned]);
        ledger.Adjust(2, 3, -4);
        using var stream = new MemoryStream();
        ledger.Write(stream);

        var read = new SlaveLedger();
        stream.Position = 0;
        read.Read(stream);

        Assert.Equal(ledger.Records.Keys, read.Records.Keys);
        foreach (var (id, r) in ledger.Records)
        {
            var c = read.Find(id)!;
            Assert.Equal((r.Bond, r.Since, r.Hours, r.Obedience, r.Hope, r.Escapes, r.Escaping),
                (c.Bond, c.Since, c.Hours, c.Obedience, c.Hope, c.Escapes, c.Escaping));
        }
        read.Step(8, [Player with { Escaping = true }, Owned]);
        Assert.Equal(3, read.Find(1)!.Hours);
    }

    [Fact]
    public void A_newer_save_leaves_the_ledger_empty()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) w.Write(99);
        var ledger = new SlaveLedger();
        ledger.Step(0, [Player]);

        stream.Position = 0;
        ledger.Read(stream);

        Assert.Empty(ledger.Records);
    }
}
