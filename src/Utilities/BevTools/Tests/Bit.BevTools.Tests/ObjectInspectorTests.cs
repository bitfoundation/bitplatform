
namespace Bit.BevTools.Tests;

[TestClass]
public class ObjectInspectorTests
{
    private static BevToolsObjectInspector Create(Action<BevToolsOptions>? configure = null)
    {
        var options = new BevToolsOptions();
        configure?.Invoke(options);
        return new BevToolsObjectInspector(options, new BevToolsRedactor(options.SensitiveNamePatterns));
    }

    private sealed class Node
    {
        public string Name { get; set; } = "root";

        public Node? Next { get; set; }

        public string Password { get; set; } = "hunter2";

        [BevToolsSensitive]
        public string Handle { get; set; } = "secret-handle";

        public List<int> Numbers { get; } = [1, 2, 3];

        public Dictionary<string, string> Map { get; } = new() { ["a"] = "x" };

        public string Throws => throw new InvalidOperationException("nope");

        public Action Callback { get; set; } = () => { };
    }

    private sealed record Account(string Owner, [property: BevToolsIgnore] string Note);

    private readonly record struct Grant(string User, [property: BevToolsSensitive] string Handle);

    private sealed record Pass(string Holder, [BevToolsSensitive] string Code);

    private readonly record struct Badge(string Holder, [BevToolsSensitive] string Code);

    // Read through UnreadableConstructorType only: a type is cached by its underlying type, so no other test may use it.
    private sealed record Voucher(string Holder, [BevToolsSensitive] string Code);

    private record Ticket(string Holder, string Code);

    // Its Code binds to the property Ticket declares, so the attribute sits on a constructor of another type than the property's.
    private sealed record GateTicket(string Holder, [BevToolsSensitive] string Code) : Ticket(Holder, Code);

    // Not a record: its parameter makes no property, and the Code it declares holds something else.
    private sealed class Lock([BevToolsSensitive] string Code)
    {
        public string Code { get; } = "#" + Code.Length;
    }

    [TestMethod]
    public void Json_is_flattened_member_by_member_with_sensitive_names_redacted()
    {
        var json = System.Text.Json.JsonDocument.Parse("{\"cart\":{\"items\":2,\"lines\":[{\"sku\":\"A\"}],\"token\":\"abc\"}}").RootElement;
        var flat = Create().Flatten(json, maxDepth: 5);
        Assert.AreEqual("2", flat["cart.items"]);
        Assert.AreEqual("\"A\"", flat["cart.lines[0].sku"]);
        Assert.AreEqual(BevToolsRedactor.RedactedValue, flat["cart.token"]);
    }

    [TestMethod]
    public void ToString_is_not_shown_for_a_type_with_an_ignored_or_sensitive_member()
    {
        var inspector = Create();

        Assert.IsFalse(inspector.Describe("account", new Account("ada", "do-not-show")).Display.Contains("do-not-show", StringComparison.Ordinal));
        Assert.IsFalse(inspector.Describe("grant", new Grant("ada", "opaque-handle")).Display.Contains("opaque-handle", StringComparison.Ordinal));
    }

    [TestMethod]
    public void A_sensitive_positional_parameter_redacts_the_property_the_record_makes_of_it()
    {
        var inspector = Create();

        Assert.IsFalse(inspector.Describe("pass", new Pass("ada", "opaque-code")).Display.Contains("opaque-code", StringComparison.Ordinal));
        Assert.IsFalse(inspector.Describe("badge", new Badge("ada", "opaque-code")).Display.Contains("opaque-code", StringComparison.Ordinal));
        var children = inspector.Children(new Pass("ada", "opaque-code"), "");
        Assert.AreEqual(BevToolsNodeKind.Redacted, children.Single(c => c.Name == nameof(Pass.Code)).Kind);
        Assert.AreEqual("\"ada\"", children.Single(c => c.Name == nameof(Pass.Holder)).Display);
        Assert.AreEqual(BevToolsRedactor.RedactedValue, inspector.Flatten(new Pass("ada", "opaque-code"))[nameof(Pass.Code)]);
    }

    [TestMethod]
    public void A_sensitive_constructor_parameter_of_a_class_does_not_redact_a_property_of_the_same_name()
    {
        var children = Create().Children(new Lock("opaque-code"), "");

        Assert.AreEqual("\"#11\"", children.Single(c => c.Name == nameof(Lock.Code)).Display);
    }

    [TestMethod]
    public void A_sensitive_positional_parameter_of_a_derived_record_redacts_the_property_it_inherits()
    {
        var inspector = Create();

        Assert.IsFalse(inspector.Describe("ticket", new GateTicket("ada", "opaque-code")).Display.Contains("opaque-code", StringComparison.Ordinal));
        var children = inspector.Children(new GateTicket("ada", "opaque-code"), "");
        Assert.AreEqual(BevToolsNodeKind.Redacted, children.Single(c => c.Name == nameof(GateTicket.Code)).Kind);
        Assert.AreEqual("\"ada\"", children.Single(c => c.Name == nameof(GateTicket.Holder)).Display);
        Assert.AreEqual("\"opaque-code\"", inspector.Children(new Ticket("ada", "opaque-code"), "").Single(c => c.Name == nameof(Ticket.Code)).Display,
            "only the derived record marks it");
    }

    /// <summary>
    /// A constructor whose parameter or attribute types are in an assembly that is not loaded throws when it is read. The
    /// type's other constructors still count, and expanding the object does not fail.
    /// </summary>
    [TestMethod]
    public void A_constructor_that_cannot_be_read_is_skipped()
    {
        var redactor = new BevToolsRedactor(new BevToolsOptions().SensitiveNamePatterns);
        var type = new UnreadableConstructorType();

        Assert.IsTrue(redactor.IsSensitive(new ReflectedProperty(typeof(Voucher).GetProperty(nameof(Voucher.Code))!, type)));
        Assert.IsFalse(redactor.IsSensitive(new ReflectedProperty(typeof(Voucher).GetProperty(nameof(Voucher.Holder))!, type)));
    }

    // Read through TrimmedType only: a type is cached by its underlying type, so no other test may use it. Its own
    // ToString leaves the PrintMembers the compiler generates uncalled, so trimming removes that too.
    private sealed record Permit(string Holder, [BevToolsSensitive] string Code)
    {
        public override string ToString() => Holder;
    }

    /// <summary>
    /// Trimming removes a record's <c>==</c> when the app never calls it, and its <c>PrintMembers</c> when a
    /// <c>ToString</c> of its own doesn't call it. Its <c>Equals(object)</c> override is kept, and still tells it is a
    /// record, so its sensitive positional parameter still redacts its property.
    /// </summary>
    [TestMethod]
    public void A_record_whose_equality_operator_trimming_removed_is_still_a_record()
    {
        var redactor = new BevToolsRedactor(new BevToolsOptions().SensitiveNamePatterns);
        var trimmed = new TrimmedType(typeof(Permit), "op_Equality", "op_Inequality", "PrintMembers");

        Assert.IsTrue(redactor.IsSensitive(new ReflectedProperty(typeof(Permit).GetProperty(nameof(Permit.Code))!, trimmed)));
        Assert.IsFalse(redactor.IsSensitive(new ReflectedProperty(typeof(Permit).GetProperty(nameof(Permit.Holder))!, trimmed)));
    }

    // Read through TrimmedType only, like Permit. Its PrintMembers is its own, so not compiler generated.
    private sealed record Seal(string Holder, [BevToolsSensitive] string Code)
    {
        private bool PrintMembers(System.Text.StringBuilder builder)
        {
            builder.Append(Holder);
            return true;
        }
    }

    [TestMethod]
    public void A_record_with_its_own_PrintMembers_whose_equality_operator_trimming_removed_is_still_a_record()
    {
        var redactor = new BevToolsRedactor(new BevToolsOptions().SensitiveNamePatterns);
        var trimmed = new TrimmedType(typeof(Seal), "op_Equality", "op_Inequality");

        Assert.IsTrue(redactor.IsSensitive(new ReflectedProperty(typeof(Seal).GetProperty(nameof(Seal.Code))!, trimmed)));
        Assert.IsFalse(redactor.IsSensitive(new ReflectedProperty(typeof(Seal).GetProperty(nameof(Seal.Holder))!, trimmed)));
    }

    [TestMethod]
    public void A_record_is_told_apart_by_its_compiler_generated_Equals_without_its_equality_operator()
    {
        foreach (var record in (Type[])[typeof(Pass), typeof(Ticket), typeof(Badge), typeof(Permit), typeof(Seal)])
        {
            Assert.IsTrue(BevToolsRedactor.IsRecord(record), record.Name);
            Assert.IsTrue(BevToolsRedactor.IsRecord(new TrimmedType(record, "op_Equality", "op_Inequality", "PrintMembers")), record.Name + ", trimmed");
            Assert.IsFalse(BevToolsRedactor.IsRecord(new TrimmedType(record, "op_Equality", "op_Inequality", nameof(Equals))), record.Name + ", with neither");
        }

        Assert.IsFalse(BevToolsRedactor.IsRecord(typeof(Lock)));
        Assert.IsFalse(BevToolsRedactor.IsRecord(typeof(OwnEquality)), "a class's own Equals and == are not the compiler's");
    }

    private sealed class OwnEquality
    {
        public override bool Equals(object? obj) => ReferenceEquals(this, obj);

        public override int GetHashCode() => 0;

        public static bool operator ==(OwnEquality? left, OwnEquality? right) => Equals(left, right);

        public static bool operator !=(OwnEquality? left, OwnEquality? right) => !Equals(left, right);
    }

    /// <summary>A type as trimming leaves it: without the methods named.</summary>
    private sealed class TrimmedType(Type type, params string[] removed) : System.Reflection.TypeDelegator(type)
    {
        public override System.Reflection.MethodInfo[] GetMethods(System.Reflection.BindingFlags bindingAttr) =>
            [.. base.GetMethods(bindingAttr).Where(m => !removed.Contains(m.Name))];
    }

    /// <summary><see cref="Voucher"/>, with one more constructor that throws as one with a missing parameter type does.</summary>
    private sealed class UnreadableConstructorType() : System.Reflection.TypeDelegator(typeof(Voucher))
    {
        public override System.Reflection.ConstructorInfo[] GetConstructors(System.Reflection.BindingFlags bindingAttr) =>
            [new UnreadableConstructor(), .. typeof(Voucher).GetConstructors(bindingAttr)];
    }

    private sealed class UnreadableConstructor : System.Reflection.ConstructorInfo
    {
        public override System.Reflection.MethodAttributes Attributes => System.Reflection.MethodAttributes.Public;

        public override RuntimeMethodHandle MethodHandle => throw new NotSupportedException();

        public override Type? DeclaringType => typeof(Voucher);

        public override string Name => ConstructorName;

        public override Type? ReflectedType => typeof(Voucher);

        public override System.Reflection.ParameterInfo[] GetParameters() => throw new FileNotFoundException("Could not load file or assembly 'Optional.Dependency'.");

        public override System.Reflection.MethodImplAttributes GetMethodImplementationFlags() => System.Reflection.MethodImplAttributes.IL;

        public override object Invoke(System.Reflection.BindingFlags invokeAttr, System.Reflection.Binder? binder, object?[]? parameters, System.Globalization.CultureInfo? culture) => throw new NotSupportedException();

        public override object? Invoke(object? obj, System.Reflection.BindingFlags invokeAttr, System.Reflection.Binder? binder, object?[]? parameters, System.Globalization.CultureInfo? culture) => throw new NotSupportedException();

        public override object[] GetCustomAttributes(bool inherit) => [];

        public override object[] GetCustomAttributes(Type attributeType, bool inherit) => [];

        public override bool IsDefined(Type attributeType, bool inherit) => false;
    }

    /// <summary>A property as read from <paramref name="reflectedType"/>, the way <c>Type.GetProperties</c> on it reports one.</summary>
    private sealed class ReflectedProperty(System.Reflection.PropertyInfo property, Type reflectedType) : System.Reflection.PropertyInfo
    {
        public override System.Reflection.PropertyAttributes Attributes => property.Attributes;

        public override bool CanRead => property.CanRead;

        public override bool CanWrite => property.CanWrite;

        public override Type PropertyType => property.PropertyType;

        public override Type? DeclaringType => reflectedType;

        public override string Name => property.Name;

        public override Type? ReflectedType => reflectedType;

        public override System.Reflection.MethodInfo[] GetAccessors(bool nonPublic) => property.GetAccessors(nonPublic);

        public override System.Reflection.MethodInfo? GetGetMethod(bool nonPublic) => property.GetGetMethod(nonPublic);

        public override System.Reflection.MethodInfo? GetSetMethod(bool nonPublic) => property.GetSetMethod(nonPublic);

        public override System.Reflection.ParameterInfo[] GetIndexParameters() => property.GetIndexParameters();

        public override object? GetValue(object? obj, System.Reflection.BindingFlags invokeAttr, System.Reflection.Binder? binder, object?[]? index, System.Globalization.CultureInfo? culture) => property.GetValue(obj, invokeAttr, binder, index, culture);

        public override void SetValue(object? obj, object? value, System.Reflection.BindingFlags invokeAttr, System.Reflection.Binder? binder, object?[]? index, System.Globalization.CultureInfo? culture) => property.SetValue(obj, value, invokeAttr, binder, index, culture);

        public override object[] GetCustomAttributes(bool inherit) => property.GetCustomAttributes(inherit);

        public override object[] GetCustomAttributes(Type attributeType, bool inherit) => property.GetCustomAttributes(attributeType, inherit);

        public override bool IsDefined(Type attributeType, bool inherit) => property.IsDefined(attributeType, inherit);
    }

    [TestMethod]
    public void Json_shows_its_size_below_Full_and_its_keys_checked_at_Full()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"user":"ada","accessToken":"opaque","items":[1,2]}""");
        var options = new BevToolsOptions();
        var shallow = new BevToolsObjectInspector(options, new BevToolsRedactor(options.SensitiveNamePatterns), valueAccess: BevToolsValueAccess.Shallow);

        Assert.AreEqual("JsonElement (3 properties)", shallow.Describe("json", document.RootElement).Display);
        Assert.AreEqual("{\"user\": \"ada\", \"accessToken\": " + BevToolsRedactor.RedactedValue + ", \"items\": [1, 2]}", Create().Describe("json", document.RootElement).Display);
    }

    [TestMethod]
    public void Json_is_diffed_member_by_member_only_at_Full()
    {
        // What a state provider that snapshots as JSON hands over (Blex does).
        using var document = System.Text.Json.JsonDocument.Parse("""{"Cart":{"customerEmail":"bob@x.test","items":[1,2]}}""");
        var options = new BevToolsOptions();
        var shallow = new BevToolsObjectInspector(options, new BevToolsRedactor(options.SensitiveNamePatterns), valueAccess: BevToolsValueAccess.Shallow);

        Assert.IsEmpty(shallow.Flatten(document.RootElement), "below Full, JSON is its type and size, as an object is");

        var full = Create().Flatten(document.RootElement);
        Assert.AreEqual("\"bob@x.test\"", full["Cart.customerEmail"]);
        Assert.AreEqual("2", full["Cart.items[1]"]);
    }

    [TestMethod]
    public void Redacts_by_name_and_by_attribute()
    {
        var inspector = Create();
        var children = inspector.Children(new Node(), "");
        Assert.AreEqual(BevToolsRedactor.RedactedValue, children.Single(c => c.Name == "Password").Display);
        Assert.AreEqual(BevToolsNodeKind.Redacted, children.Single(c => c.Name == "Handle").Kind);
        Assert.AreEqual("\"root\"", children.Single(c => c.Name == "Name").Display);
    }

    [TestMethod]
    public void Detects_cycles_along_the_expansion_path()
    {
        var inspector = Create();
        var a = new Node { Name = "a" };
        var b = new Node { Name = "b", Next = a };
        a.Next = b;

        var level1 = inspector.Children(a, "Next");
        var next = level1.Single(c => c.Name == "Next");
        Assert.AreEqual(BevToolsNodeKind.Circular, next.Kind);
        Assert.IsFalse(next.IsExpandable);
    }

    [TestMethod]
    public void Throwing_getters_are_reported_not_propagated()
    {
        var inspector = Create();
        var throws = inspector.Children(new Node(), "").Single(c => c.Name == "Throws");
        Assert.AreEqual(BevToolsNodeKind.Error, throws.Kind);
        Assert.Contains("InvalidOperationException", throws.Display);
    }

    [TestMethod]
    public void Collections_and_dictionaries_are_lazy_and_capped()
    {
        var inspector = Create(o => o.MaxCollectionItems = 2);
        var root = inspector.Describe("numbers", new List<int> { 1, 2, 3, 4 });
        Assert.AreEqual(BevToolsNodeKind.Collection, root.Kind);
        Assert.AreEqual(4, root.Count);
        var children = inspector.Children(new List<int> { 1, 2, 3, 4 }, "");
        Assert.AreEqual(3, children.Count); // 2 items + "…"
        Assert.AreEqual("[1]", children[1].Name);

        var dict = inspector.Children(new Node(), "Map");
        Assert.ContainsSingle(dict);
        Assert.AreEqual("a", dict[0].Name);
        Assert.AreEqual("Map[a]", dict[0].Path);
    }

    [TestMethod]
    public void Special_values_are_summarized_not_traversed()
    {
        var inspector = Create();
        var children = inspector.Children(new Node(), "");
        var callback = children.Single(c => c.Name == "Callback");
        Assert.AreEqual(BevToolsNodeKind.Special, callback.Kind);
        Assert.StartsWith("delegate", callback.Display);
        Assert.IsFalse(callback.IsExpandable);
    }

    [TestMethod]
    public void Long_strings_are_truncated()
    {
        var inspector = Create(o => o.MaxStringLength = 20);
        var node = inspector.Describe("s", new string('x', 100));
        Assert.Contains("+80 chars", node.Display);
    }

    [TestMethod]
    public void Flatten_and_diff_report_changed_added_and_removed_paths()
    {
        var inspector = Create();
        var before = new Node { Name = "one" };
        var flatBefore = inspector.Flatten(before);
        before.Name = "two";
        before.Numbers.Add(4);
        var flatAfter = inspector.Flatten(before);

        var diff = BevToolsObjectInspector.Diff(flatBefore, flatAfter);
        Assert.Contains(d => d.Path == "Name" && d.Before == "\"one\"" && d.After == "\"two\"", diff);
        Assert.Contains(d => d.Path == "Numbers[3]" && d.Kind == "added", diff);
        Assert.DoesNotContain(d => d.Path == "Numbers", diff); // parent collapsed in favour of the specific child change
        Assert.AreEqual(BevToolsRedactor.RedactedValue, flatAfter["Password"]);
    }

    /// <summary>
    /// Parameter capture walks every parameter of a component on every captured render, so the walks share one
    /// budget. A spent budget still writes each value's own entry: a parameter missing from the snapshot would be
    /// reported as removed and then added, instead of simply compared at the top level.
    /// </summary>
    [TestMethod]
    public void Named_flatten_shares_the_budget_and_always_writes_the_root_entry()
    {
        var inspector = Create();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        inspector.FlattenNamed(result, "First", new Node(), member: null, maxDepth: 2, maxItems: 25, maxEntries: 150, BevToolsObjectInspector.FlattenDeadline());
        Assert.AreEqual("\"root\"", result["First.Name"]);
        Assert.AreEqual(BevToolsRedactor.RedactedValue, result["First.Password"]);
        Assert.Contains("First.Numbers[2]", result.Keys);
        var walked = result.Count;

        // Spent wall-clock budget: the root entry is written, nothing below it is read (Throws would be).
        inspector.FlattenNamed(result, "Second", new Node(), member: null, maxDepth: 2, maxItems: 25, maxEntries: 150, deadline: 0);
        Assert.AreEqual(walked + 1, result.Count);
        Assert.Contains("Second", result.Keys);

        // The entry cap counts the whole dictionary, so it is the caller's running total that bounds the walk.
        inspector.FlattenNamed(result, "Third", new Node(), member: null, maxDepth: 2, maxItems: 25, maxEntries: result.Count + 2, BevToolsObjectInspector.FlattenDeadline());
        Assert.AreEqual(walked + 1 + 2, result.Count);
    }

    [TestMethod]
    public void Max_depth_is_enforced()
    {
        var inspector = Create(o => o.MaxInspectionDepth = 2);
        var chain = new Node { Next = new Node { Next = new Node { Next = new Node() } } };
        var deep = inspector.Children(chain, "Next.Next");
        Assert.AreEqual(BevToolsNodeKind.Special, deep.Single(c => c.Name == "Next").Kind);
    }

    [TestMethod]
    public void Dictionary_entries_with_sensitive_keys_are_redacted_when_expanded()
    {
        // Flatten (state diffs) already redacted these by path; the expandable tree showed them in plain text.
        var inspector = Create();
        var headers = new Dictionary<string, object?>
        {
            ["Authorization"] = "Bearer eyJhbGciOi",
            ["password"] = new[] { 'h', 'u', 'n', 't', 'e', 'r', '2' },
            ["Accept"] = "application/json",
        };

        var children = inspector.Children(headers, "");

        Assert.AreEqual(BevToolsNodeKind.Redacted, children.Single(c => c.Name == "Authorization").Kind);
        Assert.AreEqual(BevToolsNodeKind.Redacted, children.Single(c => c.Name == "password").Kind);
        Assert.AreEqual("\"application/json\"", children.Single(c => c.Name == "Accept").Display);
        Assert.IsEmpty(inspector.Children(headers, "[password]"));
        Assert.DoesNotContain(c => c.Display.Contains("eyJ", StringComparison.Ordinal), children);
    }
}
