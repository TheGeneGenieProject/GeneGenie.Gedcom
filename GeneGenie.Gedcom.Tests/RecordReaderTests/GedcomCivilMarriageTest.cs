// <copyright file="GedcomCivilMarriageTest.cs" company="GeneGenie.com">
// Copyright (c) GeneGenie.com. All Rights Reserved.
// Licensed under the GNU Affero General Public License v3.0. See LICENSE in the project root for license information.
// </copyright>

namespace GeneGenie.Gedcom.Tests.RecordReaderTests;

/// <summary>
/// Tests for MRCI, the civil marriage that MacFamilyTree writes on a family (issue #188). It isn't in the
/// GEDCOM specification, but in a real file it was the only marriage of most families, so the reader
/// reads it as an event and <see cref="GedcomFamilyRecord.Marriage"/> falls back to it.
/// </summary>
public sealed class GedcomCivilMarriageTest : IDisposable
{
    private readonly TempGedcomFiles files = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        files.Dispose();
    }

    /// <summary>
    /// Every event type has a tag and a description, because both are looked up by the type's number and
    /// a type added to the enum without them would fail only when it is used.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    [Theory]
    [MemberData(nameof(EventTypes))]
    public void Every_event_type_has_a_tag(GedcomEventType eventType)
    {
        var exception = Record.Exception(() => GedcomEvent.TypeToTag(eventType));

        Assert.Null(exception);
    }

    /// <summary>
    /// Every event type has a description, for the same reason it has a tag.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    [Theory]
    [MemberData(nameof(EventTypes))]
    public void Every_event_type_has_a_description(GedcomEventType eventType)
    {
        var exception = Record.Exception(() => GedcomEvent.TypeToReadable(eventType));

        Assert.Null(exception);
    }

    /// <summary>
    /// A civil marriage is read as an event of its own type, so an application can show it.
    /// </summary>
    [Fact]
    public void Civil_marriage_is_read_as_an_event()
    {
        var path = files.Write(Family("1 MRCI", "2 DATE 12 MAY 1900", "2 PLAC Springfield"));

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal(GedcomEventType.MRCI, database.Families.Single().Events.Single().EventType);
    }

    /// <summary>
    /// A civil marriage keeps its date, like any other event.
    /// </summary>
    [Fact]
    public void Civil_marriage_keeps_its_date()
    {
        var path = files.Write(Family("1 MRCI", "2 DATE 12 MAY 1900", "2 PLAC Springfield"));

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal("12 MAY 1900", database.Families.Single().Events.Single().Date.DateString);
    }

    /// <summary>
    /// A family whose only marriage is a civil one has that as its marriage, so code that reads
    /// <see cref="GedcomFamilyRecord.Marriage"/> doesn't think the couple never married.
    /// </summary>
    [Fact]
    public void Marriage_falls_back_to_the_civil_marriage()
    {
        var path = files.Write(Family("1 MRCI", "2 DATE 12 MAY 1900"));

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal(GedcomEventType.MRCI, database.Families.Single().Marriage.EventType);
    }

    /// <summary>
    /// A family with both kinds of marriage has the MARR one as its marriage, wherever it is in the
    /// family, because MARR is the specification's tag and the one other programs read.
    /// </summary>
    /// <param name="lines">The family's marriage lines, separated by bars.</param>
    [Theory]
    [InlineData("1 MRCI|2 DATE 3 JUN 1905|1 MARR|2 DATE 4 JUN 1905")]
    [InlineData("1 MARR|2 DATE 4 JUN 1905|1 MRCI|2 DATE 3 JUN 1905")]
    public void Marriage_prefers_the_marriage_event(string lines)
    {
        var path = files.Write(Family(lines.Split('|')));

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal(GedcomEventType.MARR, database.Families.Single().Marriage.EventType);
    }

    /// <summary>
    /// A civil marriage is read, so it isn't reported as an unknown tag.
    /// </summary>
    [Fact]
    public void Civil_marriage_is_not_reported()
    {
        var path = files.Write(Family("1 MRCI", "2 DATE 12 MAY 1900"));

        var reader = GedcomRecordReader.CreateReader(path);

        Assert.Empty(reader.Warnings);
    }

    /// <summary>
    /// A civil marriage and the lines under it are saved as they were read.
    /// </summary>
    /// <param name="line">A line of the civil marriage, with its level.</param>
    [Theory]
    [InlineData("1 MRCI")]
    [InlineData("2 DATE 12 MAY 1900")]
    [InlineData("2 PLAC Springfield")]
    public void Civil_marriage_is_saved_as_read(string line)
    {
        var database = GedcomRecordReader.CreateReader(files.Write(Family("1 MRCI", "2 DATE 12 MAY 1900", "2 PLAC Springfield"))).Database;

        var saved = File.ReadAllLines(SaveTo(database));

        Assert.Contains(line, saved);
    }

    /// <summary>
    /// A civil marriage is saved once, not again each time the file is read and saved.
    /// </summary>
    [Fact]
    public void Civil_marriage_is_saved_once()
    {
        var database = GedcomRecordReader.CreateReader(files.Write(Family("1 MRCI", "2 DATE 12 MAY 1900"))).Database;
        var reloaded = GedcomRecordReader.CreateReader(SaveTo(database)).Database;

        var saved = File.ReadAllLines(SaveTo(reloaded));

        Assert.Single(saved, line => line == "1 MRCI");
    }

    /// <summary>
    /// A valid EVEN whose TYPE describes a civil marriage stays an EVEN, so a file that follows the
    /// specification isn't saved with MacFamilyTree's non-standard tag.
    /// </summary>
    [Fact]
    public void Event_described_as_a_civil_marriage_is_not_saved_as_one()
    {
        var path = files.Write(Family("1 EVEN", "2 TYPE " + GedcomEvent.TypeToReadable(GedcomEventType.MRCI), "2 DATE 12 MAY 1900"));
        var database = GedcomRecordReader.CreateReader(path).Database;

        var saved = File.ReadAllLines(SaveTo(database));

        Assert.DoesNotContain("1 MRCI", saved);
    }

    /// <summary>
    /// Gets every event type, for the tests that check each one.
    /// </summary>
    /// <returns>The event types.</returns>
    public static TheoryData<GedcomEventType> EventTypes()
    {
        return new TheoryData<GedcomEventType>(Enum.GetValues<GedcomEventType>());
    }

    private static IEnumerable<string> Family(params string[] lines)
    {
        string[] family = ["0 @I1@ INDI", "1 NAME John /Doe/", "1 FAMS @F1@", "0 @F1@ FAM", "1 HUSB @I1@"];

        return TempGedcomFiles.Gedcom("UTF-8", [.. family, .. lines]);
    }

    private string SaveTo(GedcomDatabase database)
    {
        var output = files.NewPath();
        GedcomRecordWriter.OutputGedcom(database, output);
        return output;
    }
}
