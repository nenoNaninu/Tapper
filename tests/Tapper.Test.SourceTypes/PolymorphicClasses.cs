using System.Text.Json.Serialization;

namespace Tapper.Test.SourceTypes;

[TranspilationSource]
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(Accepted), "accepted")]
[JsonDerivedType(typeof(Rejected), "rejected")]
public abstract record Decision;

[TranspilationSource]
public sealed record Accepted : Decision;

[TranspilationSource]
public sealed record Rejected(string Reason) : Decision;

// Default discriminator ("$type"), int discriminator, base members.
[TranspilationSource]
[JsonDerivedType(typeof(Circle), 1)]
[JsonDerivedType(typeof(Square), 2)]
public abstract class Shape
{
    public string Name { get; set; } = "";
}

[TranspilationSource]
public class Circle : Shape
{
    public double Radius { get; set; }
}

[TranspilationSource]
public class Square : Shape
{
    public double Side { get; set; }
}

// Not abstract: falls back to the regular output.
[TranspilationSource]
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ConcreteDerived), "derived")]
public class ConcreteBase
{
    public int Id { get; set; }
}

[TranspilationSource]
public class ConcreteDerived : ConcreteBase
{
    public int Extra { get; set; }
}

// A derived type without [TranspilationSource]: falls back to the regular output.
[TranspilationSource]
[JsonDerivedType(typeof(AnnotatedDerived), "annotated")]
[JsonDerivedType(typeof(UnannotatedDerived), "unannotated")]
public abstract class PartiallyAnnotatedBase
{
    public int Id { get; set; }
}

[TranspilationSource]
public class AnnotatedDerived : PartiallyAnnotatedBase
{
}

public class UnannotatedDerived : PartiallyAnnotatedBase
{
}

// Discriminator values that need escaping.
[TranspilationSource]
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type-tag")]
[JsonDerivedType(typeof(EscapedDerived), "quote\"backslash\\newline\n")]
public abstract class EscapedBase
{
}

[TranspilationSource]
public class EscapedDerived : EscapedBase
{
}
