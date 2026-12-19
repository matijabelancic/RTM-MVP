using System.Globalization;
using System.Text;

namespace Rtm.Domain.Rules;

public sealed class RuleSyntaxException(string message, int position)
    : Exception($"{message} (at position {position})")
{
    public int Position { get; } = position;
}

/// <summary>
/// Recursive-descent parser for the rule language.
/// <code>
/// rule    := or
/// or      := and ("or" and)*
/// and     := not ("and" not)*
/// not     := "not" not | compare
/// compare := add (("=" | "!=" | "&lt;" | "&lt;=" | "&gt;" | "&gt;=") add)?
/// add     := mul (("+" | "-") mul)*
/// mul     := unary (("*" | "/") unary)*
/// unary   := "-" unary | primary
/// primary := number | ref | ident "(" args? ")" | "(" or ")"
/// ref     := "{" code "." code ("." (code | "*") "." code)? "}"
/// </code>
/// </summary>
public sealed class RuleParser
{
    private readonly List<Token> _tokens;
    private int _index;

    private RuleParser(List<Token> tokens) => _tokens = tokens;

    public static Expr Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var parser = new RuleParser(Tokenize(text));
        var expr = parser.ParseOr();
        if (parser.Current.Kind != TokenKind.End)
        {
            throw new RuleSyntaxException($"Unexpected '{parser.Current.Text}'", parser.Current.Position);
        }

        return expr;
    }

    private Token Current => _tokens[_index];

    private Token Advance() => _tokens[_index++];

    private bool Match(TokenKind kind, string? text = null)
    {
        if (Current.Kind == kind && (text is null || Current.Text == text))
        {
            _index++;
            return true;
        }

        return false;
    }

    private Expr ParseOr()
    {
        var left = ParseAnd();
        while (Match(TokenKind.Keyword, "or"))
        {
            left = new BinaryExpr("or", left, ParseAnd());
        }

        return left;
    }

    private Expr ParseAnd()
    {
        var left = ParseNot();
        while (Match(TokenKind.Keyword, "and"))
        {
            left = new BinaryExpr("and", left, ParseNot());
        }

        return left;
    }

    private Expr ParseNot() =>
        Match(TokenKind.Keyword, "not") ? new UnaryExpr("not", ParseNot()) : ParseCompare();

    private Expr ParseCompare()
    {
        var left = ParseAdd();
        if (Current.Kind == TokenKind.Operator && Current.Text is "=" or "!=" or "<" or "<=" or ">" or ">=")
        {
            var op = Advance().Text;
            return new BinaryExpr(op, left, ParseAdd());
        }

        return left;
    }

    private Expr ParseAdd()
    {
        var left = ParseMul();
        while (Current.Kind == TokenKind.Operator && Current.Text is "+" or "-")
        {
            var op = Advance().Text;
            left = new BinaryExpr(op, left, ParseMul());
        }

        return left;
    }

    private Expr ParseMul()
    {
        var left = ParseUnary();
        while (Current.Kind == TokenKind.Operator && Current.Text is "*" or "/")
        {
            var op = Advance().Text;
            left = new BinaryExpr(op, left, ParseUnary());
        }

        return left;
    }

    private Expr ParseUnary() =>
        Match(TokenKind.Operator, "-") ? new UnaryExpr("-", ParseUnary()) : ParsePrimary();

    private Expr ParsePrimary()
    {
        var token = Current;
        switch (token.Kind)
        {
            case TokenKind.Number:
                _index++;
                return new NumberLiteral(decimal.Parse(token.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
            case TokenKind.Reference:
                _index++;
                return ParseReference(token);
            case TokenKind.Identifier:
                _index++;
                if (!Match(TokenKind.Operator, "("))
                {
                    throw new RuleSyntaxException($"Expected '(' after function '{token.Text}'", Current.Position);
                }

                var args = new List<Expr>();
                if (!Match(TokenKind.Operator, ")"))
                {
                    do
                    {
                        args.Add(ParseOr());
                    }
                    while (Match(TokenKind.Operator, ","));

                    if (!Match(TokenKind.Operator, ")"))
                    {
                        throw new RuleSyntaxException("Expected ')'", Current.Position);
                    }
                }

                return new CallExpr(token.Text.ToLowerInvariant(), args);
            case TokenKind.Operator when token.Text == "(":
                _index++;
                var inner = ParseOr();
                if (!Match(TokenKind.Operator, ")"))
                {
                    throw new RuleSyntaxException("Expected ')'", Current.Position);
                }

                return inner;
            case TokenKind.End:
                throw new RuleSyntaxException("Unexpected end of expression", token.Position);
            default:
                throw new RuleSyntaxException($"Unexpected '{token.Text}'", token.Position);
        }
    }

    private static Expr ParseReference(Token token)
    {
        var parts = token.Text.Split('.');
        if (parts.Any(string.IsNullOrWhiteSpace))
        {
            throw new RuleSyntaxException($"Empty part in reference {{{token.Text}}}", token.Position);
        }

        return parts.Length switch
        {
            2 => new FieldRef(parts[0], parts[1]),
            4 => new CellRef(parts[0], parts[1], parts[2], parts[3]),
            _ => throw new RuleSyntaxException(
                $"Reference {{{token.Text}}} must be {{FORM.FIELD}} or {{FORM.TABLE.ROW.COLUMN}}", token.Position),
        };
    }

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            var start = i;
            if (c == '{')
            {
                var end = text.IndexOf('}', i + 1);
                if (end < 0)
                {
                    throw new RuleSyntaxException("Unclosed '{'", i);
                }

                tokens.Add(new Token(TokenKind.Reference, text[(i + 1)..end].Trim(), start));
                i = end + 1;
            }
            else if (char.IsDigit(c) || (c == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1])))
            {
                var sb = new StringBuilder();
                var seenDot = false;
                while (i < text.Length && (char.IsDigit(text[i]) || (text[i] == '.' && !seenDot)))
                {
                    seenDot |= text[i] == '.';
                    sb.Append(text[i++]);
                }

                tokens.Add(new Token(TokenKind.Number, sb.ToString(), start));
            }
            else if (char.IsLetter(c) || c == '_')
            {
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }

                var word = text[start..i];
                var lower = word.ToLowerInvariant();
                tokens.Add(lower is "and" or "or" or "not"
                    ? new Token(TokenKind.Keyword, lower, start)
                    : new Token(TokenKind.Identifier, word, start));
            }
            else
            {
                var two = i + 1 < text.Length ? text.Substring(i, 2) : string.Empty;
                if (two is "<=" or ">=" or "!=" or "<>")
                {
                    tokens.Add(new Token(TokenKind.Operator, two == "<>" ? "!=" : two, start));
                    i += 2;
                }
                else if ("+-*/=<>(),".Contains(c, StringComparison.Ordinal))
                {
                    tokens.Add(new Token(TokenKind.Operator, c.ToString(), start));
                    i++;
                }
                else
                {
                    throw new RuleSyntaxException($"Unexpected character '{c}'", i);
                }
            }
        }

        tokens.Add(new Token(TokenKind.End, string.Empty, text.Length));
        return tokens;
    }

    private enum TokenKind
    {
        Number,
        Reference,
        Identifier,
        Keyword,
        Operator,
        End,
    }

    private readonly record struct Token(TokenKind Kind, string Text, int Position);
}
