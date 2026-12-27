using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

/// <summary>
/// Pins the filter tree of BL-57 (<see cref="BitDataGridFilter"/>): what a group of conditions means, that the rows in
/// memory and the expression an <see cref="IQueryable{T}"/> provider runs agree on every tree, that the fields are an
/// allow-list, the limits, the JSON form, validation, the sentence it is described by and copying.
/// </summary>
[TestClass]
public class BitDataGridFilterTreeTests
{
    public enum Level
    {
        Low,
        [Display(Name = "Middle")] Medium,
        High,
    }

    public sealed class Address
    {
        public string? City { get; set; }
    }

    public sealed class Row
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public decimal? Price { get; set; }
        public int Stock { get; set; }
        public DateTime? Date { get; set; }
        public DateTimeOffset When { get; set; }
        public Level Level { get; set; }
        public bool Active { get; set; }
        public Guid Key { get; set; }
        public Address? Address { get; set; }
        public string Secret { get; set; } = "hidden";
    }

    private static readonly List<BitDataGridFilterField> Fields =
    [
        new() { Id = "Name", ValueType = typeof(string) },
        new() { Id = "Price", ValueType = typeof(decimal?) },
        new() { Id = "Stock", ValueType = typeof(int) },
        new() { Id = "Date", ValueType = typeof(DateTime?) },
        new() { Id = "When", ValueType = typeof(DateTimeOffset) },
        new() { Id = "Level", ValueType = typeof(Level) },
        new() { Id = "Active", ValueType = typeof(bool) },
        new() { Id = "Key", ValueType = typeof(Guid) },
        new() { Id = "City", Path = "Address.City", Title = "City", ValueType = typeof(string) },
    ];

    private static List<Row> Rows() =>
    [
        new() { Id = 1, Name = "Apple", Price = 10m, Stock = 5, Date = new DateTime(2024, 1, 1, 9, 0, 0), Level = Level.Low, Active = true, Address = new() { City = "Paris" } },
        new() { Id = 2, Name = "banana", Price = null, Stock = 0, Date = new DateTime(2024, 1, 31, 18, 0, 0), Level = Level.Medium, Active = false, Address = null },
        new() { Id = 3, Name = null, Price = 2.5m, Stock = 12, Date = null, Level = Level.High, Active = true, Address = new() { City = null } },
        new() { Id = 4, Name = "", Price = 7m, Stock = 3, Date = new DateTime(2024, 2, 1), Level = Level.Medium, Active = true, Address = new() { City = "Rome" } },
        new() { Id = 5, Name = "Cherry", Price = 20m, Stock = 1, Date = new DateTime(2023, 12, 31, 23, 0, 0), Level = Level.Low, Active = false, Address = new() { City = "paris" } },
    ];

    private static BitDataGridFilterDescriptor C(string field, BitDataGridFilterOperator op, object? value = null)
        => new() { ColumnId = field, Operator = op, Value = value };

    private static BitDataGridFilterGroup G(BitDataGridFilterLogic logic, params BitDataGridFilterNode[] children)
        => new() { Logic = logic, Children = [.. children] };

    private static BitDataGridFilterGroup All(params BitDataGridFilterNode[] children) => G(BitDataGridFilterLogic.And, children);

    private static BitDataGridFilterGroup Any(params BitDataGridFilterNode[] children) => G(BitDataGridFilterLogic.Or, children);

    // The ids of the rows the filter keeps, in memory and through an IQueryable; the two must agree.
    private static int[] Ids(BitDataGridFilterNode? filter, IEnumerable<BitDataGridFilterField>? fields = null, List<Row>? rows = null)
    {
        rows ??= Rows();
        fields ??= Fields;
        var inMemory = BitDataGridFilter.Apply(rows, filter, fields).Select(r => r.Id).ToArray();
        var queried = BitDataGridFilter.Apply(rows.AsQueryable(), filter, fields).Select(r => r.Id).ToArray();
        CollectionAssert.AreEqual(inMemory, queried, "the rows in memory and the IQueryable disagree");

        // The form a provider translates keeps the same rows, but for the cultures whose lower case is their own.
        var translated = BitDataGridFilter.ToExpression<Row>(filter, fields)?.Compile() ?? (static _ => true);
        CollectionAssert.AreEqual(inMemory, rows.Where(translated).Select(r => r.Id).ToArray(), "the rows in memory and the expression disagree");
        return inMemory;
    }

    // ------------------------------------------------------------------------------------------------- The tree

    [TestMethod]
    public void AGroupMatchesAllOrAnyOfItsParts()
    {
        CollectionAssert.AreEqual(new[] { 1, 4 }, Ids(All(C("Active", BitDataGridFilterOperator.Equals, true), C("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 5))));
        CollectionAssert.AreEqual(new[] { 1, 2, 4, 5 }, Ids(Any(C("Active", BitDataGridFilterOperator.Equals, false), C("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 5))));

        // Category is any of Low, High, and not (Price at least 15 or Stock is 0).
        var nested = All(
            C("Level", BitDataGridFilterOperator.In, new object[] { Level.Low, "High" }),
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Negated = true,
                Children = [C("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 15), C("Stock", BitDataGridFilterOperator.Equals, 0)],
            });
        CollectionAssert.AreEqual(new[] { 1, 3 }, Ids(nested));
    }

    [TestMethod]
    public void WhatCannotBeAppliedIsLeftOutNeverReadAsFalse()
    {
        var everyRow = new[] { 1, 2, 3, 4, 5 };

        // A half-built condition alone in an OR group leaves the group with nothing, which is no criterion.
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("", BitDataGridFilterOperator.Unspecified))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Price", BitDataGridFilterOperator.Unspecified, 5))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Price", BitDataGridFilterOperator.GreaterThan))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Name", BitDataGridFilterOperator.Contains, "  "))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Stock", BitDataGridFilterOperator.GreaterThan, "not a number"))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Level", BitDataGridFilterOperator.In, Array.Empty<object>()))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Price", BitDataGridFilterOperator.Between, new object?[] { null, "" }))));
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Price", BitDataGridFilterOperator.Equals, null))), "null is IsEmpty's to match");
        CollectionAssert.AreEqual(everyRow, Ids(Any(C("Price", (BitDataGridFilterOperator)99, 1))));
        CollectionAssert.AreEqual(everyRow, Ids(new BitDataGridFilterGroup { Negated = true }), "an empty group is no filter, negated or not");

        // An operator the type cannot compare by: text on a number, an order on text, a Guid or a boolean.
        CollectionAssert.AreEqual(everyRow, Ids(All(C("Stock", BitDataGridFilterOperator.Contains, "1"))));
        CollectionAssert.AreEqual(everyRow, Ids(All(C("Name", BitDataGridFilterOperator.GreaterThan, "b"))));
        CollectionAssert.AreEqual(everyRow, Ids(All(C("Key", BitDataGridFilterOperator.LessThan, Guid.Empty))));
        CollectionAssert.AreEqual(everyRow, Ids(All(C("Active", BitDataGridFilterOperator.Between, new object[] { false, true }))));

        // The complete part of a group still applies.
        CollectionAssert.AreEqual(new[] { 1, 5 }, Ids(Any(C("Price", BitDataGridFilterOperator.Unspecified), C("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 10))));
        Assert.IsNull(BitDataGridFilter.ToExpression<Row>(Any(C("", BitDataGridFilterOperator.Unspecified)), Fields));
        Assert.IsTrue(BitDataGridFilter.ToPredicate<Row>(null, Fields)(new Row()));
    }

    [TestMethod]
    public void NotOfAConditionMatchesNullsAsItDoesInMemory()
    {
        // NOT (Price > 5): Price is null on row 2, which "Price > 5" never matches, so its negation does.
        var notGreater = new BitDataGridFilterGroup { Negated = true, Children = [C("Price", BitDataGridFilterOperator.GreaterThan, 5)] };
        CollectionAssert.AreEqual(new[] { 2, 3 }, Ids(notGreater));

        // NotEquals and DoesNotContain take the nulls; Between and NotBetween never do.
        CollectionAssert.AreEqual(new[] { 2, 3, 4, 5 }, Ids(All(C("Price", BitDataGridFilterOperator.NotEquals, 10))));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Ids(All(C("Name", BitDataGridFilterOperator.DoesNotContain, "r"))));
        CollectionAssert.AreEqual(new[] { 3, 4, 5 }, Ids(All(C("Price", BitDataGridFilterOperator.NotBetween, new object[] { 8, 15 }))));

        // A null on the way to a nested property reads as null.
        CollectionAssert.AreEqual(new[] { 2, 3 }, Ids(All(C("City", BitDataGridFilterOperator.IsEmpty))));
        CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Ids(All(C("City", BitDataGridFilterOperator.NotEquals, "PARIS"))));
    }

    [TestMethod]
    public void EachOperatorKeepsTheMeaningItHasInTheGrid()
    {
        // Text ignores case, and a null value never contains anything.
        CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(All(C("Name", BitDataGridFilterOperator.Contains, "A"))));
        CollectionAssert.AreEqual(new[] { 2 }, Ids(All(C("Name", BitDataGridFilterOperator.StartsWith, "BAN"))));
        CollectionAssert.AreEqual(new[] { 5 }, Ids(All(C("Name", BitDataGridFilterOperator.EndsWith, "RRY"))));
        CollectionAssert.AreEqual(new[] { 1, 5 }, Ids(All(C("City", BitDataGridFilterOperator.Equals, "Paris"))));
        CollectionAssert.AreEqual(new[] { 3, 4 }, Ids(All(C("Name", BitDataGridFilterOperator.IsEmpty))));
        CollectionAssert.AreEqual(new[] { 1, 2, 5 }, Ids(All(C("Name", BitDataGridFilterOperator.IsNotEmpty))));

        // Values are coerced to the property's type: text, a long, a JSON element.
        CollectionAssert.AreEqual(new[] { 3 }, Ids(All(C("Stock", BitDataGridFilterOperator.Equals, "12"))));
        CollectionAssert.AreEqual(new[] { 1, 3 }, Ids(All(C("Stock", BitDataGridFilterOperator.GreaterThanOrEqual, 5L))));
        CollectionAssert.AreEqual(new[] { 2, 4 }, Ids(All(C("Level", BitDataGridFilterOperator.Equals, JsonDocument.Parse("\"medium\"").RootElement))));

        // A midnight date means its whole day.
        CollectionAssert.AreEqual(new[] { 2 }, Ids(All(C("Date", BitDataGridFilterOperator.Equals, new DateTime(2024, 1, 31)))));
        CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(All(C("Date", BitDataGridFilterOperator.In, new object[] { "2024-01-01", new DateTime(2024, 1, 31) }))));

        // A set may match null, and its members are coerced one by one.
        CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(All(C("Price", BitDataGridFilterOperator.In, new object?[] { null, "10" }))));
        CollectionAssert.AreEqual(new[] { 3, 4, 5 }, Ids(All(C("Price", BitDataGridFilterOperator.NotIn, new object?[] { null, 10 }))));
        CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Ids(All(C("Name", BitDataGridFilterOperator.NotIn, new[] { "APPLE", "cherry" }))));
    }

    [TestMethod]
    public void BetweenIncludesBothBoundsAndTheWholeLastDay()
    {
        CollectionAssert.AreEqual(new[] { 1, 4 }, Ids(All(C("Price", BitDataGridFilterOperator.Between, new object[] { 7, "10" }))));
        CollectionAssert.AreEqual(new[] { 3, 4 }, Ids(All(C("Price", BitDataGridFilterOperator.Between, new object?[] { null, 7 }))));
        CollectionAssert.AreEqual(new[] { 1, 5 }, Ids(All(C("Price", BitDataGridFilterOperator.Between, new object?[] { 10, null }))));

        // 31 January at 18:00 is inside [1 Jan, 31 Jan]; 31 December at 23:00 is not.
        CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(All(C("Date", BitDataGridFilterOperator.Between, new object[] { new DateTime(2024, 1, 1), new DateTime(2024, 1, 31) }))));

        // Bounds in the wrong order match nothing, and the negation everything that is not null.
        CollectionAssert.AreEqual(Array.Empty<int>(), Ids(All(C("Price", BitDataGridFilterOperator.Between, new object[] { 10, 7 }))));
        CollectionAssert.AreEqual(new[] { 1, 3, 4, 5 }, Ids(All(C("Price", BitDataGridFilterOperator.NotBetween, new object[] { 10, 7 }))));
    }

    [TestMethod]
    public void DateTimeOffsetsCompareTheirOwnCalendarDays()
    {
        var rows = Rows();
        rows[0].When = new DateTimeOffset(2024, 5, 1, 23, 0, 0, TimeSpan.FromHours(2));
        rows[1].When = new DateTimeOffset(2024, 5, 2, 1, 0, 0, TimeSpan.Zero);

        var day = new DateTimeOffset(2024, 5, 1, 0, 0, 0, TimeSpan.Zero);
        CollectionAssert.AreEqual(new[] { 1 }, Ids(All(C("When", BitDataGridFilterOperator.Equals, day)), rows: rows));
        CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(All(C("When", BitDataGridFilterOperator.Between, new object[] { day, day.AddDays(1) })), rows: rows));
    }

    [TestMethod]
    public void BothEvaluatorsAgreeOnGeneratedTreesAndRows()
    {
        var random = new Random(16_093);
        var rows = Enumerable.Range(1, 120).Select(i => NextRow(random, i)).ToList();
        var narrowed = 0;
        var emptied = 0;

        for (var i = 0; i < 400; i++)
        {
            var tree = NextGroup(random, depth: 1);
            var inMemory = BitDataGridFilter.Apply(rows, tree, Fields).Select(r => r.Id).ToArray();
            if (inMemory.Length < rows.Count) narrowed++;
            if (inMemory.Length == 0) emptied++;
            var queried = BitDataGridFilter.Apply(rows.AsQueryable(), tree, Fields).Select(r => r.Id).ToArray();
            CollectionAssert.AreEqual(inMemory, queried, $"tree {i}: {BitDataGridFilter.ToJson(tree)}");
            var translated = BitDataGridFilter.ToExpression<Row>(tree, Fields)?.Compile() ?? (static _ => true);
            CollectionAssert.AreEqual(inMemory, rows.Where(translated).Select(r => r.Id).ToArray(), $"tree {i} as an expression");

            // And the tree read back from its JSON keeps the same rows.
            var read = BitDataGridFilter.FromJson(BitDataGridFilter.ToJson(tree), Fields);
            CollectionAssert.AreEqual(inMemory, BitDataGridFilter.Apply(rows, read, Fields).Select(r => r.Id).ToArray(), $"tree {i} from JSON");
        }

        // The trees exercise the evaluators rather than being left out whole: most keep some rows and drop others.
        Assert.IsTrue(narrowed - emptied > 160, $"{narrowed} trees narrowed the rows, {emptied} of them to none");
    }

    private static readonly string?[] Names = ["apple", "Apple", "banana", "Cherry", "", null, "date"];
    private static readonly string?[] Cities = ["Paris", "paris", "Rome", null];

    private static Row NextRow(Random random, int id) => new()
    {
        Id = id,
        Name = Names[random.Next(Names.Length)],
        Price = random.Next(5) == 0 ? null : random.Next(0, 40) / 2m,
        Stock = random.Next(-3, 15),
        Date = random.Next(5) == 0 ? null : new DateTime(2024, 1, 1).AddHours(random.Next(0, 24 * 60)),
        When = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromHours(random.Next(-5, 6))).AddHours(random.Next(0, 24 * 60)),
        Level = (Level)random.Next(3),
        Active = random.Next(2) == 0,
        Key = new Guid(random.Next(4), 0, 0, new byte[8]),
        Address = random.Next(6) == 0 ? null : new() { City = Cities[random.Next(Cities.Length)] },
    };

    private static BitDataGridFilterGroup NextGroup(Random random, int depth)
    {
        var group = new BitDataGridFilterGroup
        {
            Logic = random.Next(2) == 0 ? BitDataGridFilterLogic.And : BitDataGridFilterLogic.Or,
            Negated = random.Next(4) == 0,
        };

        var count = random.Next(depth == 1 ? 1 : 0, 4);
        for (var i = 0; i < count; i++)
        {
            group.Children.Add(depth < 4 && random.Next(4) == 0 ? NextGroup(random, depth + 1) : NextCondition(random));
        }

        return group;
    }

    private static BitDataGridFilterDescriptor NextCondition(Random random)
    {
        var field = Fields[random.Next(Fields.Count)];
        var ops = Enum.GetValues<BitDataGridFilterOperator>();
        var op = ops[random.Next(ops.Length)];

        object? One() => field.Id switch
        {
            "Name" => random.Next(3) == 0 ? Names[random.Next(Names.Length)]?.ToUpperInvariant() : new[] { "a", "AN", "rry", "apple", " " }[random.Next(5)],
            "City" => Cities[random.Next(Cities.Length)],
            "Price" => random.Next(6) == 0 ? "abc" : random.Next(3) == 0 ? (object)(random.Next(0, 40) / 2.0).ToString(CultureInfo.InvariantCulture) : random.Next(0, 40) / 2m,
            "Stock" => random.Next(-3, 15),
            "Date" => random.Next(2) == 0 ? new DateTime(2024, 1, 1).AddDays(random.Next(60)) : new DateTime(2024, 1, 1).AddHours(random.Next(24 * 60)),
            "When" => new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(random.Next(60)),
            "Level" => random.Next(2) == 0 ? (Level)random.Next(3) : ((Level)random.Next(3)).ToString().ToLowerInvariant(),
            "Active" => random.Next(2) == 0,
            "Key" => new Guid(random.Next(4), 0, 0, new byte[8]),
            _ => null,
        };

        object? value = op switch
        {
            BitDataGridFilterOperator.In or BitDataGridFilterOperator.NotIn => Enumerable.Range(0, random.Next(0, 4)).Select(_ => random.Next(6) == 0 ? null : One()).ToList(),
            BitDataGridFilterOperator.Between or BitDataGridFilterOperator.NotBetween => new List<object?> { random.Next(5) == 0 ? null : One(), random.Next(5) == 0 ? null : One() },
            _ => random.Next(10) == 0 ? null : One(),
        };

        return C(random.Next(20) == 0 ? "Secret" : field.Id, op, value);
    }

    public sealed class Reading
    {
        public int Id { get; set; }
        public double Value { get; set; }
        public float? Ratio { get; set; }
        public string? Text { get; set; }
        public Shelf? Shelf { get; set; }
    }

    public sealed class Shelf
    {
        public int Stock { get; set; }
    }

    // The ids of the readings the filter keeps, in memory and over an AsQueryable(); the two must agree.
    private static int[] ReadingIds(List<Reading> rows, BitDataGridFilterNode filter, IEnumerable<BitDataGridFilterField> fields)
    {
        var inMemory = BitDataGridFilter.Apply(rows, filter, fields).Select(r => r.Id).ToArray();
        CollectionAssert.AreEqual(inMemory, BitDataGridFilter.Apply(rows.AsQueryable(), filter, fields).Select(r => r.Id).ToArray());
        return inMemory;
    }

    [TestMethod]
    public void NaNComparesAsTheOperatorsDoAndIsFoundInASet()
    {
        var fields = BitDataGridFilterField.From<Reading>();
        List<Reading> rows =
        [
            new() { Id = 1, Value = double.NaN, Ratio = float.NaN },
            new() { Id = 2, Value = 3, Ratio = 3 },
            new() { Id = 3, Value = 9, Ratio = null },
        ];

        foreach (var (field, nan) in new (string, object)[] { ("Value", double.NaN), ("Ratio", float.NaN) })
        {
            int[] Keep(BitDataGridFilterOperator op, object? value) => ReadingIds(rows, C(field, op, value), fields);
            var other = field == "Value" ? new[] { 3 } : [];

            // No order holds for NaN, which CompareTo would rank below every number.
            CollectionAssert.AreEqual(new[] { 2 }, Keep(BitDataGridFilterOperator.LessThan, 5));
            CollectionAssert.AreEqual(new[] { 2 }, Keep(BitDataGridFilterOperator.LessThanOrEqual, 5));
            CollectionAssert.AreEqual(Array.Empty<int>(), Keep(BitDataGridFilterOperator.GreaterThanOrEqual, nan));
            CollectionAssert.AreEqual(new[] { 2 }, Keep(BitDataGridFilterOperator.Between, new object?[] { null, 5 }));
            CollectionAssert.AreEqual((int[])[1, .. other], Keep(BitDataGridFilterOperator.NotBetween, new object?[] { null, 5 }));

            // NaN is not equal to itself, but a set that holds it finds it.
            CollectionAssert.AreEqual(Array.Empty<int>(), Keep(BitDataGridFilterOperator.Equals, nan));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, Keep(BitDataGridFilterOperator.NotEquals, nan));
            CollectionAssert.AreEqual(new[] { 1 }, Keep(BitDataGridFilterOperator.In, new[] { nan }));
        }
    }

    [TestMethod]
    public void ASetHoldsTheMembersOfEveryKindItIsGiven()
    {
        // Days and moments together: a member at midnight is its whole day, another one the moment alone.
        CollectionAssert.AreEqual(new[] { 1, 5 }, Ids(C("Date", BitDataGridFilterOperator.In, new List<object?> { new DateTime(2024, 1, 1), new DateTime(2023, 12, 31, 23, 0, 0), new DateTime(2024, 1, 31, 17, 0, 0) })));
        CollectionAssert.AreEqual(new[] { 1, 3 }, Ids(C("Date", BitDataGridFilterOperator.In, new List<object?> { null, new DateTime(2024, 1, 1) })));
        CollectionAssert.AreEqual(new[] { 2, 4, 5 }, Ids(C("Date", BitDataGridFilterOperator.NotIn, new List<object?> { null, new DateTime(2024, 1, 1) })));

        // Text by its letters alone, and a member said twice.
        CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(C("Name", BitDataGridFilterOperator.In, new[] { "APPLE", "apple", "Banana" })));
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, Ids(C("Name", BitDataGridFilterOperator.In, new[] { "APPLE", null, "Banana" })));

        // A decimal by its value, however it is written, among many.
        CollectionAssert.AreEqual(new[] { 1, 3, 4 }, Ids(C("Price", BitDataGridFilterOperator.In, Enumerable.Range(0, 500).Select(i => (object?)(i * 0.50m)).Where(v => v is not 20m).ToList())));
        CollectionAssert.AreEqual(new[] { 2, 4 }, Ids(C("Level", BitDataGridFilterOperator.In, new[] { Level.Medium, Level.Medium })));
    }

    [TestMethod]
    public void OverAnIQueryable_TheWholeTreeIsOneWhere()
    {
        var rows = Rows().AsQueryable();
        var filter = All(
            C("Name", BitDataGridFilterOperator.Contains, "a"), C("Price", BitDataGridFilterOperator.LessThan, 100m), C("Stock", BitDataGridFilterOperator.Between, new[] { 0, 50 }), C("Active", BitDataGridFilterOperator.Equals, true),
            Any(C("Level", BitDataGridFilterOperator.In, new[] { Level.Low }), C("City", BitDataGridFilterOperator.IsEmpty), C("Name", BitDataGridFilterOperator.StartsWith, "ap")),
            Any(C("Date", BitDataGridFilterOperator.GreaterThan, new DateTime(2020, 1, 1)), C("Name", BitDataGridFilterOperator.EndsWith, "e"), C("Price", BitDataGridFilterOperator.IsNotEmpty)));

        var call = (System.Linq.Expressions.MethodCallExpression)BitDataGridFilter.Apply(rows, filter, Fields).Expression;
        Assert.AreEqual(nameof(Queryable.Where), call.Method.Name);
        Assert.AreSame(rows.Expression, call.Arguments[0]);

        // Nothing to apply leaves the source as it is.
        Assert.AreSame(rows, BitDataGridFilter.Apply(rows, All(C("Name", BitDataGridFilterOperator.Contains)), Fields));
    }

    [TestMethod]
    public void TextIgnoresCaseAlikeInEveryCulture()
    {
        var fields = BitDataGridFilterField.From<Reading>();
        List<Reading> rows = [new() { Id = 1, Text = "TITLE" }, new() { Id = 2, Text = "title" }, new() { Id = 3, Text = "other" }];
        var conditions = new[]
        {
            C("Text", BitDataGridFilterOperator.Equals, "Title"),
            C("Text", BitDataGridFilterOperator.Contains, "IT"),
            C("Text", BitDataGridFilterOperator.StartsWith, "TI"),
            C("Text", BitDataGridFilterOperator.EndsWith, "itle"),
            C("Text", BitDataGridFilterOperator.In, new[] { "TITLE" }),
        };

        var culture = CultureInfo.CurrentCulture;
        try
        {
            // The lower case of I is a dotless i in Turkish, so a comparison by the culture would lose one of the two.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            foreach (var condition in conditions)
            {
                CollectionAssert.AreEqual(new[] { 1, 2 }, ReadingIds(rows, condition, fields), condition.Operator.ToString());
            }

            CollectionAssert.AreEqual(new[] { 3 }, ReadingIds(rows, C("Text", BitDataGridFilterOperator.NotEquals, "Title"), fields));

            // Written under one culture and run under another, in both forms: nothing of the first is left in either.
            var queries = conditions.Select(c => BitDataGridFilter.Apply(rows.AsQueryable(), c, fields)).ToList();
            var expressions = conditions.Select(c => BitDataGridFilter.ToExpression<Reading>(c, fields)!).ToList();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            foreach (var query in queries) CollectionAssert.AreEqual(new[] { 1, 2 }, query.Select(r => r.Id).ToArray());
            foreach (var expression in expressions) CollectionAssert.AreEqual(new[] { 1, 2 }, rows.Where(expression.Compile()).Select(r => r.Id).ToArray());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void ANullOnTheWayToAValueTypeIsMatchedByASetThatHoldsNull()
    {
        var fields = new[] { new BitDataGridFilterField { Id = "Stock", Path = "Shelf.Stock", ValueType = typeof(int) } };
        List<Reading> rows = [new() { Id = 1 }, new() { Id = 2, Shelf = new() { Stock = 5 } }, new() { Id = 3, Shelf = new() { Stock = 7 } }];

        var withNull = C("Stock", BitDataGridFilterOperator.In, new object?[] { null, 5 });
        CollectionAssert.AreEqual(new[] { 1, 2 }, ReadingIds(rows, withNull, fields));
        CollectionAssert.AreEqual(new[] { 3 }, ReadingIds(rows, C("Stock", BitDataGridFilterOperator.NotIn, new object?[] { null, 5 }), fields));
        CollectionAssert.AreEqual(new[] { 1 }, ReadingIds(rows, C("Stock", BitDataGridFilterOperator.In, new object?[] { null }), fields));
        Assert.AreEqual("Stock is any of blank, 5", BitDataGridFilter.Describe(withNull, fields, culture: CultureInfo.InvariantCulture));
        Assert.AreEqual(0, BitDataGridFilter.Validate(C("Stock", BitDataGridFilterOperator.In, new object?[] { null }), fields).Count);
    }

    // ------------------------------------------------------------------------------------------------- Allow-list

    [TestMethod]
    public void AnOperatorTheFieldDoesNotListIsLeftOutEverywhere()
    {
        var narrow = new[] { new BitDataGridFilterField { Id = "Stock", ValueType = typeof(int), Operators = [BitDataGridFilterOperator.Equals] } };
        var refused = C("Stock", BitDataGridFilterOperator.GreaterThan, 4);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Ids(refused, narrow));
        Assert.AreEqual(string.Empty, BitDataGridFilter.Describe(refused, narrow));
        CollectionAssert.AreEqual(new[] { 3 }, Ids(All(refused, C("Stock", BitDataGridFilterOperator.Equals, 12)), narrow));

        // With no list, whatever the type can be compared by applies, and is reported and described as applied: a set of
        // days, which the date editors do not offer, and an order on a field that does not say its type.
        var days = C("Date", BitDataGridFilterOperator.In, new object[] { new DateTime(2024, 1, 31) });
        CollectionAssert.AreEqual(new[] { 2 }, Ids(days));
        Assert.AreEqual(0, BitDataGridFilter.Validate(days, Fields).Count);
        Assert.AreEqual("Date is any of 01/31/2024", BitDataGridFilter.Describe(days, Fields, culture: CultureInfo.InvariantCulture));

        var untyped = new[] { new BitDataGridFilterField { Id = "Stock" } };
        CollectionAssert.AreEqual(new[] { 1, 3 }, Ids(refused, untyped));
        Assert.AreEqual(0, BitDataGridFilter.Validate(refused, untyped).Count);
    }

    [TestMethod]
    public void OnlyTheFieldsGivenAreRead()
    {
        // Secret is a property of the rows, but not a field: a tree from outside cannot read it, not even as a yes or no.
        var probe = All(C("Secret", BitDataGridFilterOperator.Equals, "nope"));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Ids(probe));

        // A field reads its own path, whatever its id is; an id is compared with case.
        CollectionAssert.AreEqual(new[] { 4 }, Ids(All(C("City", BitDataGridFilterOperator.Equals, "rome"))));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Ids(All(C("city", BitDataGridFilterOperator.Equals, "rome"))));

        // A field whose path names no property is left out, and so is every condition on it.
        var broken = new[] { new BitDataGridFilterField { Id = "X", Path = "Nope.Nothing" } };
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Ids(All(C("X", BitDataGridFilterOperator.IsEmpty)), broken));

        Assert.ThrowsExactly<ArgumentNullException>(() => BitDataGridFilter.Apply(Rows(), probe, null!));
    }

    [TestMethod]
    public void FieldsFromATypeListItsSimpleProperties()
    {
        var fields = BitDataGridFilterField.From<Row>();
        CollectionAssert.AreEqual(new[] { "Id", "Name", "Price", "Stock", "Date", "When", "Level", "Active", "Key", "Secret" }, fields.Select(f => f.Id).ToArray());
        Assert.AreEqual(typeof(decimal?), fields.Single(f => f.Id == "Price").ValueType);
        Assert.AreEqual(BitDataGridColumnDataType.Number, fields.Single(f => f.Id == "Price").EffectiveDataType);
        Assert.IsTrue(fields.Single(f => f.Id == "Level").HasOptions);
        CollectionAssert.Contains(fields.Single(f => f.Id == "Date").EffectiveOperators.ToArray(), BitDataGridFilterOperator.Between);
        CollectionAssert.DoesNotContain(fields.Single(f => f.Id == "Key").EffectiveOperators.ToArray(), BitDataGridFilterOperator.Contains);
    }

    // ------------------------------------------------------------------------------------------------- Limits

    [TestMethod]
    public void PartsPastTheLimitsAreLeftOut()
    {
        // Thirty-two levels apply; the thirty-third is left out.
        BitDataGridFilterGroup Nest(int levels)
        {
            var root = new BitDataGridFilterGroup();
            var current = root;
            for (var i = 1; i < levels; i++)
            {
                var next = new BitDataGridFilterGroup();
                current.Children.Add(next);
                current = next;
            }

            current.Children.Add(C("Stock", BitDataGridFilterOperator.Equals, 12));
            return root;
        }

        CollectionAssert.AreEqual(new[] { 3 }, Ids(Nest(BitDataGridFilter.MaxDepth)));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Ids(Nest(BitDataGridFilter.MaxDepth + 1)));

        // A group that holds itself stops at the depth limit rather than looping.
        var loop = new BitDataGridFilterGroup();
        loop.Children.Add(loop);
        loop.Children.Add(C("Stock", BitDataGridFilterOperator.Equals, 12));
        CollectionAssert.AreEqual(new[] { 3 }, Ids(loop));

        // The root and 999 conditions apply; the thousand-and-first part is left out.
        var wide = new BitDataGridFilterGroup();
        for (var i = 0; i < BitDataGridFilter.MaxNodes - 1; i++) wide.Children.Add(C("Stock", BitDataGridFilterOperator.GreaterThan, -1));
        wide.Children.Add(C("Stock", BitDataGridFilterOperator.Equals, 12));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Ids(wide));
        var issues = BitDataGridFilter.Validate(wide, Fields);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(BitDataGridFilterIssueKind.TooLarge, issues[0].Kind);
        Assert.AreSame(wide.Children[^1], issues[0].Node);
    }

    // ------------------------------------------------------------------------------------------------- JSON

    [TestMethod]
    public void JsonIsSmallNamedAndTyped()
    {
        var filter = All(
            C("Level", BitDataGridFilterOperator.In, new object[] { Level.Low, Level.High }),
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Negated = true,
                Children = [C("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 10m), C("Name", BitDataGridFilterOperator.IsEmpty)],
            },
            C("Date", BitDataGridFilterOperator.Between, new object[] { new DateTime(2024, 1, 1), new DateTime(2024, 1, 31) }));

        Assert.AreEqual(
            "{\"v\":1,\"rules\":[" +
            "{\"field\":\"Level\",\"op\":\"in\",\"value\":[\"Low\",\"High\"]}," +
            "{\"logic\":\"or\",\"not\":true,\"rules\":[{\"field\":\"Price\",\"op\":\"greaterThanOrEqual\",\"value\":10},{\"field\":\"Name\",\"op\":\"isEmpty\"}]}," +
            "{\"field\":\"Date\",\"op\":\"between\",\"value\":[\"2024-01-01T00:00:00.0000000\",\"2024-01-31T00:00:00.0000000\"]}]}",
            BitDataGridFilter.ToJson(filter));

        var read = BitDataGridFilter.FromJson(BitDataGridFilter.ToJson(filter), Fields);
        Assert.AreEqual(BitDataGridFilter.ToJson(filter), BitDataGridFilter.ToJson(read));
        var levels = (List<object?>)((BitDataGridFilterDescriptor)read.Children[0]).Value!;
        CollectionAssert.AreEqual(new object[] { Level.Low, Level.High }, levels);
        Assert.AreEqual(10m, ((BitDataGridFilterDescriptor)((BitDataGridFilterGroup)read.Children[1]).Children[0]).Value);
        CollectionAssert.AreEqual(Ids(filter), Ids(read));

        // The other value types: a day, a time, a span, a Guid, a char and a number that is not finite.
        Assert.AreEqual(
            "{\"v\":1,\"rules\":[{\"field\":\"X\",\"op\":\"in\",\"value\":[\"2024-01-31\",\"13:45:00.0000000\",\"1.02:03:04\",\"00000001-0000-0000-0000-000000000000\",\"c\",\"NaN\",1.5]}]}",
            BitDataGridFilter.ToJson(C("X", BitDataGridFilterOperator.In, new object[] { new DateOnly(2024, 1, 31), new TimeOnly(13, 45), new TimeSpan(1, 2, 3, 4), new Guid(1, 0, 0, new byte[8]), 'c', double.NaN, 1.5f })));

        // Null and a lone condition.
        Assert.AreEqual("{\"v\":1,\"rules\":[]}", BitDataGridFilter.ToJson(null));
        Assert.AreEqual("{\"v\":1,\"rules\":[{\"field\":\"Stock\",\"op\":\"equals\",\"value\":3}]}", BitDataGridFilter.ToJson(C("Stock", BitDataGridFilterOperator.Equals, 3)));
    }

    [TestMethod]
    public void JsonReadWithoutFieldsKeepsElementsThatStillApply()
    {
        var read = BitDataGridFilter.FromJson("{\"rules\":[{\"field\":\"Price\",\"op\":\"between\",\"value\":[\"7\",10]},{\"field\":\"Level\",\"op\":\"equals\",\"value\":\"medium\"}]}");
        Assert.IsInstanceOfType<JsonElement>(((BitDataGridFilterDescriptor)read.Children[0]).Value);
        CollectionAssert.AreEqual(new[] { 4 }, Ids(read));
    }

    [TestMethod]
    public void JsonKeepsTheKindOfADate()
    {
        var utc = new DateTime(2024, 5, 1, 22, 30, 0, DateTimeKind.Utc);
        var read = BitDataGridFilter.FromJson(BitDataGridFilter.ToJson(C("Date", BitDataGridFilterOperator.Equals, utc)), Fields);
        var value = (DateTime)((BitDataGridFilterDescriptor)read.Children[0]).Value!;
        Assert.AreEqual(utc, value);
        Assert.AreEqual(DateTimeKind.Utc, value.Kind);
    }

    [TestMethod]
    public void JsonReadsWhatItDoesNotKnowAsIncomplete()
    {
        // An operator of a newer release reads as Unspecified, so its condition is left out, not guessed at.
        var read = BitDataGridFilter.FromJson("{\"v\":1,\"rules\":[{\"field\":\"Price\",\"op\":\"isRoughly\",\"value\":10},{\"field\":\"Stock\",\"op\":\"3\"}]}");
        Assert.AreEqual(BitDataGridFilterOperator.Unspecified, ((BitDataGridFilterDescriptor)read.Children[0]).Operator);
        Assert.AreEqual(BitDataGridFilterOperator.Unspecified, ((BitDataGridFilterDescriptor)read.Children[1]).Operator, "a number is not a name");

        // A lone condition stands for its group, and names are read whatever their case.
        var lone = BitDataGridFilter.FromJson("{\"field\":\"Stock\",\"op\":\"GreaterThan\",\"value\":4}");
        CollectionAssert.AreEqual(new[] { 1, 3 }, Ids(lone));
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("[]")]
    [DataRow("{\"x\":1}")]
    [DataRow("{\"rules\":{}}")]
    [DataRow("{\"rules\":[1]}")]
    [DataRow("{\"logic\":\"xor\",\"rules\":[]}")]
    [DataRow("{\"not\":\"yes\",\"rules\":[]}")]
    [DataRow("{\"v\":\"1\",\"rules\":[]}")]
    public void JsonThatIsNotAFilterIsRefused(string json)
    {
        Assert.Throws<JsonException>(() => BitDataGridFilter.FromJson(json), json);
        Assert.IsFalse(BitDataGridFilter.TryFromJson(json, Fields, out var filter));
        Assert.IsNull(filter);
    }

    [TestMethod]
    public void JsonPastTheLimitsOrOfANewerVersionIsRefused()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => BitDataGridFilter.FromJson("{\"v\":2,\"rules\":[]}"));
        // Read by the serializer - a request sent to a server - it is the exception of any other JSON that does not fit.
        Assert.ThrowsExactly<JsonException>(() => JsonSerializer.Deserialize<BitDataGridFilterGroup>("{\"v\":2,\"rules\":[]}"));
        Assert.IsFalse(BitDataGridFilter.TryFromJson("{\"v\":2,\"rules\":[]}", null, out _));

        string Nest(int levels) => string.Concat(Enumerable.Repeat("{\"rules\":[", levels)) + string.Concat(Enumerable.Repeat("]}", levels));
        Assert.IsTrue(BitDataGridFilter.TryFromJson(Nest(BitDataGridFilter.MaxDepth), null, out _));
        Assert.ThrowsExactly<JsonException>(() => BitDataGridFilter.FromJson(Nest(BitDataGridFilter.MaxDepth + 1)));
        Assert.Throws<JsonException>(() => BitDataGridFilter.FromJson(Nest(500)));

        string Wide(int conditions) => "{\"rules\":[" + string.Join(",", Enumerable.Repeat("{\"field\":\"Stock\",\"op\":\"isEmpty\"}", conditions)) + "]}";
        Assert.IsTrue(BitDataGridFilter.TryFromJson(Wide(BitDataGridFilter.MaxNodes - 1), null, out _));
        Assert.ThrowsExactly<JsonException>(() => BitDataGridFilter.FromJson(Wide(BitDataGridFilter.MaxNodes)));

        Assert.IsFalse(BitDataGridFilter.TryFromJson(null, null, out _));
    }

    [TestMethod]
    public void AGridStateStillWritesItsFiltersAsItDid()
    {
        var state = new BitDataGridState { Filters = [C("Price", BitDataGridFilterOperator.GreaterThan, 5)] };
        var json = JsonSerializer.Serialize(state);
        StringAssert.Contains(json, "\"Filters\":[{\"ColumnId\":\"Price\",\"Operator\":7,\"Value\":5}]");
        Assert.IsInstanceOfType<BitDataGridFilterNode>(state.Filters[0]);
    }

    // ------------------------------------------------------------------------------------------------- Validation

    [TestMethod]
    public void ValidationSaysWhatIsLeftOutAndWhy()
    {
        var emptyGroup = new BitDataGridFilterGroup();
        var filter = All(
            C("", BitDataGridFilterOperator.Equals, 1),
            C("Nope", BitDataGridFilterOperator.Equals, 1),
            C("Price", BitDataGridFilterOperator.Unspecified, 1),
            C("Active", BitDataGridFilterOperator.GreaterThan, true),
            C("Price", BitDataGridFilterOperator.Equals),
            C("Stock", BitDataGridFilterOperator.Equals, "many"),
            C("Stock", BitDataGridFilterOperator.In, new object[] { " " }),
            C("Stock", BitDataGridFilterOperator.Between, 5),
            emptyGroup,
            C("Stock", BitDataGridFilterOperator.Between, new object?[] { null, 5 }),
            C("Name", BitDataGridFilterOperator.IsEmpty));

        var issues = BitDataGridFilter.Validate(filter, Fields);
        CollectionAssert.AreEqual(new[]
        {
            BitDataGridFilterIssueKind.MissingField,
            BitDataGridFilterIssueKind.UnknownField,
            BitDataGridFilterIssueKind.MissingOperator,
            BitDataGridFilterIssueKind.OperatorNotAllowed,
            BitDataGridFilterIssueKind.MissingValue,
            BitDataGridFilterIssueKind.InvalidValue,
            BitDataGridFilterIssueKind.EmptySet,
            BitDataGridFilterIssueKind.InvalidValue,
            BitDataGridFilterIssueKind.EmptyGroup,
        }, issues.Select(i => i.Kind).ToArray());
        Assert.AreSame(emptyGroup, issues[^1].Node);

        // A field's own operator list narrows what is allowed; an empty root is no problem.
        var narrow = new[] { new BitDataGridFilterField { Id = "Stock", ValueType = typeof(int), Operators = [BitDataGridFilterOperator.Equals] } };
        Assert.AreEqual(BitDataGridFilterIssueKind.OperatorNotAllowed, BitDataGridFilter.Validate(All(C("Stock", BitDataGridFilterOperator.LessThan, 1)), narrow).Single().Kind);
        Assert.AreEqual(0, BitDataGridFilter.Validate(new BitDataGridFilterGroup(), Fields).Count);
        Assert.AreEqual(0, BitDataGridFilter.Validate(null, Fields).Count);

        // Against the rows, the same parts are reported.
        CollectionAssert.AreEqual(issues.Select(i => (i.Node, i.Kind)).ToArray(), BitDataGridFilter.Validate<Row>(filter, Fields).Select(i => (i.Node, i.Kind)).ToArray());
    }

    [TestMethod]
    public void ValidationAgainstTheRowsReportsExactlyWhatIsLeftOut()
    {
        // A property renamed since the filter was saved, one of another type than its field says, and one whose field says none.
        var fields = new BitDataGridFilterField[]
        {
            new() { Id = "Gone", Path = "Removed", ValueType = typeof(int) },
            new() { Id = "Stock", ValueType = typeof(string) },
            new() { Id = "Price" },
        };
        var gone = C("Gone", BitDataGridFilterOperator.Equals, 1);
        var mistyped = C("Stock", BitDataGridFilterOperator.Contains, "1");
        var untyped = C("Price", BitDataGridFilterOperator.Contains, "1");
        var filter = All(gone, mistyped, untyped, C("Price", BitDataGridFilterOperator.LessThan, 5));

        Assert.AreEqual(0, BitDataGridFilter.Validate(filter, fields).Count, "the fields alone do not tell");
        CollectionAssert.AreEqual(new (BitDataGridFilterNode, BitDataGridFilterIssueKind)[]
        {
            (gone, BitDataGridFilterIssueKind.UnknownProperty),
            (mistyped, BitDataGridFilterIssueKind.OperatorNotAllowed),
            (untyped, BitDataGridFilterIssueKind.OperatorNotAllowed),
        }, BitDataGridFilter.Validate<Row>(filter, fields).Select(i => (i.Node, i.Kind)).ToArray());
        CollectionAssert.AreEqual(new[] { 3 }, Ids(filter, fields));

        // On every generated condition, no issue means it is applied, and an issue that it is not.
        var random = new Random(16_104);
        for (var i = 0; i < 2_000; i++)
        {
            var condition = NextCondition(random);
            var applied = BitDataGridFilter.ToExpression<Row>(condition, Fields) is not null;
            Assert.AreEqual(applied, BitDataGridFilter.Validate<Row>(condition, Fields).Count == 0, BitDataGridFilter.ToJson(condition));
            Assert.AreEqual(applied, BitDataGridFilter.Describe(condition, Fields).Length > 0, BitDataGridFilter.ToJson(condition));
        }
    }

    // ------------------------------------------------------------------------------------------------- Describe

    [TestMethod]
    public void DescribeWritesTheTreeAsASentence()
    {
        var fields = Fields.Select(f => f.Id switch
        {
            "Price" => new BitDataGridFilterField { Id = "Price", Title = "Price", ValueType = typeof(decimal?) },
            "Stock" => new BitDataGridFilterField
            {
                Id = "Stock",
                ValueType = typeof(int),
                Options = [new() { Value = 0, Text = "Sold out" }],
            },
            _ => f,
        }).ToList();

        var filter = All(
            C("Level", BitDataGridFilterOperator.In, new object[] { "low", Level.Medium }),
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Negated = true,
                Children = [C("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 10), C("Name", BitDataGridFilterOperator.IsEmpty)],
            },
            Any(C("Stock", BitDataGridFilterOperator.Equals, "0"), C("Active", BitDataGridFilterOperator.Equals, true)),
            C("Name", BitDataGridFilterOperator.Contains, "an"),
            C("Price", BitDataGridFilterOperator.Between, new object?[] { null, 5 }),
            C("Nope", BitDataGridFilterOperator.Equals, 1));

        Assert.AreEqual(
            "Level is any of Low, Middle and not (Price is at least 10 or Name is blank) and (Stock is Sold out or Active is Yes) " +
            "and Name contains \u201Can\u201D and Price is at most 5",
            BitDataGridFilter.Describe(filter, fields, culture: CultureInfo.InvariantCulture));

        Assert.AreEqual("Date is between 01/01/2024 and 01/31/2024",
            BitDataGridFilter.Describe(C("Date", BitDataGridFilterOperator.Between, new object[] { "2024-01-01", new DateTime(2024, 1, 31) }), Fields, culture: CultureInfo.InvariantCulture));

        var strings = new BitFilterBuilderStrings { And = "und", EqualsFormat = "{0} ist {1}" };
        Assert.AreEqual("Stock ist 1 und Stock ist 2", BitDataGridFilter.Describe(All(C("Stock", BitDataGridFilterOperator.Equals, 1), C("Stock", BitDataGridFilterOperator.Equals, 2)), Fields, strings));
        Assert.AreEqual(string.Empty, BitDataGridFilter.Describe(All(C("", BitDataGridFilterOperator.Unspecified)), Fields));
    }

    [TestMethod]
    public void DescribeGivesWayToTheEnglishWordsWhereAFormatIsNotOne()
    {
        // Every format of the words broken, whichever the sentence uses.
        var broken = new BitFilterBuilderStrings();
        foreach (var format in typeof(BitFilterBuilderStrings).GetProperties().Where(p => p.Name.EndsWith("Format"))) format.SetValue(broken, "{0");

        var number = new object[] { 1, 2 };
        BitDataGridFilterNode[] conditions =
        [
            .. new[] { BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.NotEquals, BitDataGridFilterOperator.GreaterThan, BitDataGridFilterOperator.GreaterThanOrEqual, BitDataGridFilterOperator.LessThan, BitDataGridFilterOperator.LessThanOrEqual }
                .SelectMany(op => new[] { C("Stock", op, 1), C("Date", op, new DateTime(2024, 1, 31)) }),
            .. new[] { BitDataGridFilterOperator.Contains, BitDataGridFilterOperator.DoesNotContain, BitDataGridFilterOperator.StartsWith, BitDataGridFilterOperator.EndsWith }.Select(op => C("Name", op, "a")),
            .. new[] { BitDataGridFilterOperator.In, BitDataGridFilterOperator.NotIn, BitDataGridFilterOperator.Between, BitDataGridFilterOperator.NotBetween }.Select(op => C("Stock", op, number)),
            C("Name", BitDataGridFilterOperator.IsEmpty), C("Name", BitDataGridFilterOperator.IsNotEmpty),
        ];
        var nested = new BitDataGridFilterGroup { Logic = BitDataGridFilterLogic.Or, Children = [.. conditions] };
        var negated = new BitDataGridFilterGroup { Negated = true, Children = [C("Stock", BitDataGridFilterOperator.Equals, 1)] };
        var filter = All(nested, negated);

        var english = BitDataGridFilter.Describe(filter, Fields, culture: CultureInfo.InvariantCulture);
        StringAssert.Contains(english, "Stock is between 1 and 2");
        StringAssert.Contains(english, "not (Stock is 1)");
        Assert.AreEqual(english, BitDataGridFilter.Describe(filter, Fields, broken, CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void DescribeListsTheMembersASetComparesWith()
    {
        string Describe(string field, BitDataGridFilterOperator op, object value, BitFilterBuilderStrings? strings = null)
            => BitDataGridFilter.Describe(C(field, op, value), Fields, strings, CultureInfo.InvariantCulture);

        // A null member is said, one that cannot be a value of the field is not, and neither is a null no row can hold.
        Assert.AreEqual("Price is any of blank, 10", Describe("Price", BitDataGridFilterOperator.In, new object?[] { null, "10", "abc", " " }));
        Assert.AreEqual("Price is none of blank", Describe("Price", BitDataGridFilterOperator.NotIn, new object?[] { null, "abc" }));
        Assert.AreEqual("Stock is any of 5", Describe("Stock", BitDataGridFilterOperator.In, new object?[] { null, 5, "many" }));
        Assert.AreEqual("Price is any of leer, 1", Describe("Price", BitDataGridFilterOperator.In, new object?[] { null, 1 }, new() { BlankValue = "leer" }));
    }

    // ------------------------------------------------------------------------------------------------- Clone

    [TestMethod]
    public void ACloneSharesNothingButTheValues()
    {
        var set = new List<object?> { 1, 2 };
        var filter = All(C("Stock", BitDataGridFilterOperator.In, set), Any(C("Name", BitDataGridFilterOperator.IsEmpty)));
        var copy = BitDataGridFilter.Clone(filter);

        Assert.AreEqual(BitDataGridFilter.ToJson(filter), BitDataGridFilter.ToJson(copy));
        Assert.AreNotSame(filter.Children[0], copy.Children[0]);
        Assert.AreNotSame(set, ((BitDataGridFilterDescriptor)copy.Children[0]).Value);

        ((BitDataGridFilterGroup)copy.Children[1]).Logic = BitDataGridFilterLogic.And;
        set.Add(3);
        Assert.AreEqual(BitDataGridFilterLogic.Or, ((BitDataGridFilterGroup)filter.Children[1]).Logic);
        Assert.AreEqual(2, ((List<object?>)((BitDataGridFilterDescriptor)copy.Children[0]).Value!).Count);
        Assert.IsNull(BitDataGridFilter.Clone(null));
    }
}
