// <copyright file="GedcomUnknownTagTest.cs" company="GeneGenie.com">
// Copyright (c) GeneGenie.com. All Rights Reserved.
// Licensed under the GNU Affero General Public License v3.0. See LICENSE in the project root for license information.
// </copyright>

namespace GeneGenie.Gedcom.Tests.RecordReaderTests;

/// <summary>
/// Tests for keeping tags the reader doesn't read that don't start with an underscore, such as
/// MacFamilyTree's MRCI and LABL. They aren't valid GEDCOM, but real files have them, and dropping them
/// lost data, such as the only marriage of many families (issue #188).
/// </summary>
public sealed class GedcomUnknownTagTest : IDisposable
{
    private readonly TempGedcomFiles files = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        files.Dispose();
    }

    /// <summary>
    /// An unknown tag on a family is kept with the lines under it, so an application can read it itself.
    /// </summary>
    [Fact]
    public void Unknown_tag_on_a_family_is_kept()
    {
        var path = files.Write(Example());

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal("12 MAY 1900", database.Families.Single().CustomTags.Single(tag => tag.Tag == "MRCI").Children.Single(child => child.Tag == "DATE").Value);
    }

    /// <summary>
    /// A tag that is valid elsewhere but not where it is, such as DATE directly under a source, is kept.
    /// </summary>
    [Fact]
    public void Tag_in_the_wrong_place_is_kept()
    {
        var path = files.Write(Example());

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal("1890", database.Sources.Single().CustomTags.Single(tag => tag.Tag == "DATE").Value);
    }

    /// <summary>
    /// An unknown top-level record with an id is kept, so the links to it still find it.
    /// </summary>
    [Fact]
    public void Unknown_record_is_kept()
    {
        var path = files.Write(Example());

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Equal("Brick wall", database.UserDefinedRecords.Single(record => record.Tag == "LABL").Children.Single(child => child.Tag == "TITL").Value);
    }

    /// <summary>
    /// A link to an unknown record points to it.
    /// </summary>
    [Fact]
    public void Link_to_an_unknown_record_finds_it()
    {
        var path = files.Write(Example());
        var database = GedcomRecordReader.CreateReader(path).Database;

        var record = database[database.Individuals.Single().CustomTags.Single(tag => tag.Tag == "LABL").Value];

        Assert.Equal("LABL", ((GedcomUserDefinedRecord)record).Tag);
    }

    /// <summary>
    /// A person keeps an id it shares with an unknown record, so links to the person still find them.
    /// </summary>
    /// <param name="replaceXRefs">Whether the reader replaces the file's ids.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Person_keeps_an_id_it_shares_with_an_unknown_record(bool replaceXRefs)
    {
        var path = files.Write(TempGedcomFiles.Gedcom("UTF-8", "0 @X1@ LABL", "1 TITL Brick wall", "0 @X1@ INDI", "1 NAME Jan /Roe/", "1 FAMS @F1@", "0 @F1@ FAM", "1 HUSB @X1@"));
        var database = GedcomRecordReader.CreateReader(path, replaceXRefs).Database;

        var husband = database[database.Families.Single().Husband];

        Assert.IsType<GedcomIndividualRecord>(husband);
    }

    /// <summary>
    /// Unknown tags, unknown records and the lines under them are saved as they were read.
    /// </summary>
    /// <param name="line">A line from the example, with its level.</param>
    [Theory]
    [InlineData("1 MRCI")]
    [InlineData("2 DATE 12 MAY 1900")]
    [InlineData("2 PLAC Springfield")]
    [InlineData("1 DATE 1890")]
    [InlineData("1 DEED Bought the farm")]
    [InlineData("1 TITL Brick wall")]
    public void Unknown_tag_line_is_saved_as_read(string line)
    {
        var database = GedcomRecordReader.CreateReader(files.Write(Example())).Database;
        var output = files.NewPath();

        GedcomRecordWriter.OutputGedcom(database, output);

        Assert.Contains(line, File.ReadAllLines(output));
    }

    /// <summary>
    /// An unknown tag is kept wherever it is directly under a record the library reads, such as an event,
    /// a name or a citation, and is saved there.
    /// </summary>
    /// <param name="lines">The records, with their lines separated by bars.</param>
    /// <param name="line">The unknown line, which is expected in the saved file.</param>
    [Theory]
    [InlineData("0 @I1@ INDI|1 NAME Jan /Roe/|1 BIRT|2 DATE 1900|2 CHAN|3 DATE 1 JAN 2000", "2 CHAN")]
    [InlineData("0 @I1@ INDI|1 NAME Jan /Roe/|1 BIRT|2 DATE 1900|2 CHAN|3 DATE 1 JAN 2000", "3 DATE 1 JAN 2000")]
    [InlineData("0 @I1@ INDI|1 NAME Jan /Roe/|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @S1@ SOUR|1 TITL Register|0 @I1@ INDI|1 NAME Jan /Roe/|1 SOUR @S1@|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @N1@ NOTE Hello|1 FOO Bar", "1 FOO Bar")]
    [InlineData("0 @R1@ REPO|1 NAME Archive|1 FOO Bar", "1 FOO Bar")]
    [InlineData("0 @F1@ FAM|1 MARR|2 DATE 1900|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @I1@ INDI|1 NAME Jan /Roe/|1 BIRT|2 PLAC Town|3 FOO Bar", "3 FOO Bar")]
    [InlineData("0 @I2@ INDI|1 NAME Piet /Roe/|0 @I1@ INDI|1 NAME Jan /Roe/|1 ASSO @I2@|2 RELA Friend|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @F1@ FAM|1 CHIL @I1@|0 @I1@ INDI|1 NAME Jan /Roe/|1 FAMC @F1@|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @R1@ REPO|1 NAME Archive|0 @S1@ SOUR|1 TITL Register|1 REPO @R1@|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @I1@ INDI|1 NAME Jan /Roe/|1 FAMS @F1@|0 @F1@ FAM|1 HUSB @I1@|1 SLGS|2 TEMP SLAKE|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @M1@ OBJE|1 FILE a.jpg|2 FORM jpg|0 @I1@ INDI|1 NAME Jan /Roe/|1 OBJE @M1@|2 FOO Bar", "2 FOO Bar")]
    [InlineData("0 @M1@ OBJE|1 FILE a.jpg|2 FORM jpg|1 FOO Bar", "1 FOO Bar")]
    [InlineData("0 @U1@ SUBM|1 NAME Ann Roe|1 FOO Bar", "1 FOO Bar")]
    [InlineData("0 @N1@ SUBN|1 FAMF Roe family|1 FOO Bar", "1 FOO Bar")]
    public void Unknown_tag_is_saved_where_it_was_read(string lines, string line)
    {
        var database = GedcomRecordReader.CreateReader(files.Write(TempGedcomFiles.Gedcom("UTF-8", lines.Split('|')))).Database;

        var saved = File.ReadAllLines(SaveTo(database));

        Assert.Contains(line, saved);
    }

    /// <summary>
    /// A CONC line the reader doesn't read isn't kept, because it continues the line above and on its own
    /// would be saved in the wrong place.
    /// </summary>
    [Fact]
    public void Continuation_line_is_not_kept()
    {
        var path = files.Write(TempGedcomFiles.Gedcom("UTF-8", "0 @I1@ INDI", "1 NAME Jan /Roe/", "1 BIRT Y", "2 CONC es"));

        var database = GedcomRecordReader.CreateReader(path).Database;

        Assert.Empty(database.Individuals.Single().Events.Single().CustomTags);
    }

    /// <summary>
    /// An unknown tag is saved once, not again each time the file is read and saved.
    /// </summary>
    [Fact]
    public void Unknown_tag_is_saved_once()
    {
        var database = GedcomRecordReader.CreateReader(files.Write(Example())).Database;
        var reloaded = GedcomRecordReader.CreateReader(SaveTo(database)).Database;

        var lines = File.ReadAllLines(SaveTo(reloaded));

        Assert.Single(lines, line => line == "1 MRCI");
    }

    /// <summary>
    /// An unknown tag under an event is saved once, not again each time the file is read and saved.
    /// </summary>
    [Fact]
    public void Unknown_tag_under_an_event_is_saved_once()
    {
        var path = files.Write(TempGedcomFiles.Gedcom("UTF-8", "0 @I1@ INDI", "1 NAME Jan /Roe/", "1 BIRT", "2 DATE 1900", "2 CHAN", "3 DATE 1 JAN 2000"));
        var reloaded = GedcomRecordReader.CreateReader(SaveTo(GedcomRecordReader.CreateReader(path).Database)).Database;

        var lines = File.ReadAllLines(SaveTo(reloaded));

        Assert.Single(lines, line => line == "2 CHAN");
    }

    /// <summary>
    /// Two unknown records that share an id don't stop the file loading.
    /// </summary>
    /// <param name="replaceXRefs">Whether the reader replaces the file's ids.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unknown_records_that_share_an_id_load(bool replaceXRefs)
    {
        var path = files.Write(TempGedcomFiles.Gedcom("UTF-8", "0 @L1@ LABL", "1 TITL Brick wall", "0 @L1@ LABL", "1 TITL Dead end"));

        var exception = Record.Exception(() => GedcomRecordReader.CreateReader(path, replaceXRefs));

        Assert.Null(exception);
    }

    /// <summary>
    /// The only problems reported in a file with unknown tags are the kept unknown tags, so a link to an
    /// unknown record isn't reported as pointing to a missing record or the wrong kind of record.
    /// </summary>
    [Fact]
    public void Only_kept_unknown_tags_are_reported()
    {
        var path = files.Write(Example());

        var reader = GedcomRecordReader.CreateReader(path);

        Assert.All(reader.Warnings, warning => Assert.Equal(GedcomReaderWarningCode.UnknownTagKept, warning.Code));
    }

    /// <summary>
    /// A kept unknown tag is still reported, because it isn't valid GEDCOM and the library doesn't
    /// understand it. Its own code tells callers that nothing was lost, without reading the message.
    /// </summary>
    [Fact]
    public void Kept_unknown_tag_is_reported_as_kept()
    {
        var path = files.Write(Example());

        var reader = GedcomRecordReader.CreateReader(path);

        Assert.Contains(reader.Warnings, warning => warning.Code == GedcomReaderWarningCode.UnknownTagKept && warning.Message.Contains("MRCI"));
    }

    private static IEnumerable<string> Example()
    {
        return TempGedcomFiles.Gedcom(
            "UTF-8",
            "0 @I1@ INDI",
            "1 NAME John /Doe/",
            "1 DEED Bought the farm",
            "1 LABL @L1@",
            "1 FAMS @F1@",
            "0 @F1@ FAM",
            "1 HUSB @I1@",
            "1 MRCI",
            "2 DATE 12 MAY 1900",
            "2 PLAC Springfield",
            "0 @S1@ SOUR",
            "1 TITL Parish register",
            "1 DATE 1890",
            "0 @L1@ LABL",
            "1 TITL Brick wall");
    }

    private string SaveTo(GedcomDatabase database)
    {
        var output = files.NewPath();
        GedcomRecordWriter.OutputGedcom(database, output);
        return output;
    }
}
