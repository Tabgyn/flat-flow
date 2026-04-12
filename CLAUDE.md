# FlatFlow — Claude Code Instructions

## File Locations

- **Specs** must be saved to `docs/specs/`.
- **Plans** must be saved to `docs/plans/`.

## Commits and Pull Requests

- **Do not add Claude as a co-author.** Never include `Co-Authored-By: Claude` or any Anthropic `noreply` address in commit messages or PR descriptions.

## Testing

- **Do not use FluentAssertions.** Use xUnit 2 built-in assertions only: `Assert.Equal`, `Assert.True`, `Assert.False`, `Assert.Throws<T>`, `Assert.Contains`, `Assert.Single`, `Assert.Empty`, `Assert.IsType<T>`, `Assert.NotNull`, etc.
- Do not add `FluentAssertions` as a package reference to any project.
