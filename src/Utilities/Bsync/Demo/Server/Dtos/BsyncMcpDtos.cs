namespace Bit.Bsync.Demo.Server.Dtos;

/// <summary>One of the documents the MCP server hands out: the README or a guide under docs/.</summary>
public record BsyncDocumentDto
{
    /// <summary>The name GetBsyncDocument takes: "readme", or a guide's file name without its extension.</summary>
    public required string Name { get; init; }

    /// <summary>The document's own title, its level-one heading.</summary>
    public required string Title { get; init; }

    /// <summary>"Readme" or "Guide".</summary>
    public required string Kind { get; init; }

    /// <summary>The first sentence of its opening paragraph, when it has one.</summary>
    public string? Summary { get; init; }

    public required int Lines { get; init; }

    /// <summary>The keys of its sections, in reading order.</summary>
    public required string[] Sections { get; init; }
}

/// <summary>One heading of a document, with the key GetBsyncDocument finds it by.</summary>
public record BsyncDocumentSectionDto
{
    /// <summary>The name of the document the section is in.</summary>
    public required string Document { get; init; }

    public required string Heading { get; init; }

    /// <summary>The heading, or "Parent > Heading" for a heading the document uses more than once.</summary>
    public required string Key { get; init; }

    public required int Level { get; init; }

    public string? Parent { get; init; }

    public required int Lines { get; init; }
}

public record BsyncApiTypeDto
{
    public required string Name { get; init; }

    public required string Kind { get; init; }

    public required string Package { get; init; }

    public string? Summary { get; init; }
}

public record BsyncApiMemberDto
{
    public required string Name { get; init; }

    public required string Kind { get; init; }

    public string? Type { get; init; }

    public string? Signature { get; init; }

    public string? Default { get; init; }

    public bool Required { get; init; }

    public string? Summary { get; init; }

    public string? Remarks { get; init; }
}

public record BsyncApiTypeDetailsDto
{
    public required string Name { get; init; }

    public required string FullName { get; init; }

    public required string Kind { get; init; }

    public required string Package { get; init; }

    public string? BaseType { get; init; }

    public string[]? Implements { get; init; }

    public string? Summary { get; init; }

    public string? Remarks { get; init; }

    public required BsyncApiMemberDto[] Members { get; init; }
}

public record BsyncSourceFileDto
{
    public required string Path { get; init; }

    public required string Kind { get; init; }

    public string? Description { get; init; }

    public required int Lines { get; init; }
}

/// <summary>One hit of SearchBsync, with the exact call that returns all of it.</summary>
public record BsyncSearchHitDto
{
    public required string Kind { get; init; }

    public required string Title { get; init; }

    public string? Context { get; init; }

    /// <summary>The follow-up call, ready to make as it is.</summary>
    public required string Tool { get; init; }

    public required string Snippet { get; init; }
}

public record BsyncSearchResultDto
{
    public required BsyncSearchHitDto[] Hits { get; init; }

    /// <summary>Whether more hits matched than were returned.</summary>
    public bool HasMore { get; init; }

    /// <summary>The words the query was searched by, said only when nothing matched.</summary>
    public string[]? Terms { get; init; }

    /// <summary>What to do next, said only when nothing matched.</summary>
    public string? Message { get; init; }

    /// <summary>The closest names, when nothing matched.</summary>
    public string[]? DidYouMean { get; init; }
}
