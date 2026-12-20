using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bit.CodeAnalyzers.SystemAnalyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bit.CodeAnalyzers.SystemCodeFixes;

/// <summary>
/// Casts an enum argument of a call to JS to its underlying type. JS interop writes an enum as its number, so JS receives
/// the same value.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(JSInteropValueTypeAnalyzer)), Shared]
public class JSInteropValueTypeCodeFixProvider : CodeFixProvider
{
    private const string Title = "Pass the enum as its number";

    public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(JSInteropValueTypeAnalyzer.DiagnosticId);

    public sealed override FixAllProvider GetFixAllProvider()
    {
        return WellKnownFixAllProviders.BatchFixer;
    }

    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics.First();

        if (diagnostic.Properties.TryGetValue(JSInteropValueTypeAnalyzer.UnderlyingTypeProperty, out var underlyingType) is false || underlyingType is null)
            return;

        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

        if (root?.FindNode(context.Span, getInnermostNodeForTie: true) is not ExpressionSyntax expression)
            return;

        context.RegisterCodeFix(CodeAction.Create(Title, c => CastToUnderlyingType(context.Document, expression, underlyingType, c), equivalenceKey: Title), diagnostic);
    }

    private static async Task<Document> CastToUnderlyingType(Document document, ExpressionSyntax expression, string underlyingType, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        var operand = expression is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax
            ? expression.WithoutTrivia()
            : SyntaxFactory.ParenthesizedExpression(expression.WithoutTrivia());

        var cast = SyntaxFactory.CastExpression(SyntaxFactory.ParseTypeName(underlyingType), operand)
            .WithTriviaFrom(expression);

        return document.WithSyntaxRoot(root!.ReplaceNode(expression, cast));
    }
}
