using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace FlatFlow.Hierarchical;

/// <summary>
/// Reads a multi-record flat file according to a <see cref="FileLayoutDefinition"/> and
/// returns an aggregated <see cref="FileResult"/>.
/// </summary>
public sealed class HierarchicalFlatReader : IDisposable
{
    private readonly StreamReader _reader;
    private readonly FileLayoutDefinition _layout;
    private readonly LayoutOptions _options;
    private bool _disposed;

    public HierarchicalFlatReader(Stream stream, FileLayoutDefinition layout, LayoutOptions? options = null)
    {
        _reader  = new StreamReader(stream, System.Text.Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: false);
        _layout  = layout;
        _options = options ?? new LayoutOptions();
    }

    public FileResult Read()
    {
        var result       = new FileResult();
        var flatNodes    = CollectAllRecordNodes(_layout.Nodes);
        var groupNode    = FindGroupNode(_layout.Nodes);
        var recordCounts = new Dictionary<object, int>();

        GroupResult? currentGroup = null;
        int groupIndex = 0;
        long lineNumber = 0;

        string? rawLine;
        while ((rawLine = _reader.ReadLine()) != null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(rawLine))
                continue;

            // Try to identify which node matches this line
            bool matched = false;
            foreach (var (node, isInGroup) in flatNodes)
            {
                if (!IdentifyNode(node, rawLine))
                    continue;

                matched = true;

                if (isInGroup && groupNode != null)
                {
                    // Detect group boundary: line matches the FIRST child of the group
                    // and the group allows repetition (AllowMany) — start a new group.
                    var firstChild = groupNode.Children[0];
                    if (node == firstChild && groupNode.Cardinality.AllowMany)
                    {
                        // Close previous group before starting a new one
                        if (currentGroup != null)
                            result.AddGroup(currentGroup);
                        currentGroup = new GroupResult(groupIndex++);
                    }
                    else if (currentGroup == null)
                    {
                        // First encounter of a group record — open first group
                        currentGroup = new GroupResult(groupIndex++);
                    }

                    // Dispatch to group
                    object record;
                    try
                    {
                        record = MapRecord(node, rawLine);
                    }
                    catch (Exception ex)
                    {
                        var err = new FlatFlowError(
                            lineNumber: lineNumber,
                            category:   ErrorCategory.Conversion,
                            message:    ex.Message,
                            rawLine:    rawLine,
                            innerException: ex);
                        var action = _options.OnRecordError?.Invoke(err) ?? ErrorAction.Throw;
                        if (action == ErrorAction.Throw) throw new FlatFlowException(err);
                        if (action == ErrorAction.Collect)
                        {
                            result.AddError(err);
                            currentGroup?.AddError(err);
                            // currentGroup stays open; it will be closed at the next boundary or
                            // file-level record. FinalizeErrors deduplicates any overlap.
                        }
                        // Skip: matched=true prevents HandleUnknownRecord from firing.
                        break;
                    }
                    DispatchToGroupResult(node, record, currentGroup!);
                }
                else
                {
                    // File-level node — close any open group first
                    if (currentGroup != null)
                    {
                        result.AddGroup(currentGroup);
                        currentGroup = null;
                    }

                    object record;
                    try
                    {
                        record = MapRecord(node, rawLine);
                    }
                    catch (Exception ex)
                    {
                        var err = new FlatFlowError(
                            lineNumber: lineNumber,
                            category:   ErrorCategory.Conversion,
                            message:    ex.Message,
                            rawLine:    rawLine,
                            innerException: ex);
                        var action = _options.OnRecordError?.Invoke(err) ?? ErrorAction.Throw;
                        if (action == ErrorAction.Throw) throw new FlatFlowException(err);
                        if (action == ErrorAction.Collect) result.AddError(err);
                        break;
                    }
                    DispatchToFileResult(node, record, result);
                }

                // Track record count for cardinality validation
                recordCounts[node] = recordCounts.TryGetValue(node, out var c) ? c + 1 : 1;

                break;
            }

            if (!matched)
                HandleUnknownRecord(rawLine, lineNumber, result);
        }

        // Close final open group
        if (currentGroup != null)
        {
            result.AddGroup(currentGroup);
            currentGroup = null;
        }

        ValidateCardinality(_layout.Nodes, result, recordCounts);
        result.FinalizeErrors();
        return result;
    }

    // -------------------------------------------------------------------------
    // Layout helpers
    // -------------------------------------------------------------------------

    /// <summary>
    /// Flattens the layout tree into (node, isInGroup) pairs.
    /// RecordLayoutNodes at the top level have isInGroup=false; those inside a GroupLayoutNode
    /// have isInGroup=true.
    /// </summary>
    private static List<(object node, bool isInGroup)> CollectAllRecordNodes(
        IReadOnlyList<ILayoutNode> nodes)
    {
        var result = new List<(object, bool)>();
        foreach (var n in nodes)
        {
            if (n is GroupLayoutNode g)
            {
                foreach (var child in g.Children)
                    result.Add((child, true));
            }
            else
            {
                result.Add((n, false));
            }
        }
        return result;
    }

    private static GroupLayoutNode? FindGroupNode(IReadOnlyList<ILayoutNode> nodes)
    {
        foreach (var n in nodes)
            if (n is GroupLayoutNode g)
                return g;
        return null;
    }

    // -------------------------------------------------------------------------
    // Error handling
    // -------------------------------------------------------------------------

    private void ValidateCardinality(
        IReadOnlyList<ILayoutNode> nodes,
        FileResult result,
        Dictionary<object, int> counts)
    {
        foreach (var node in nodes)
        {
            if (node is GroupLayoutNode)
            {
                // Skip group-level validation for now (handled per-group)
                continue;
            }

            int count = counts.TryGetValue(node, out var c) ? c : 0;
            var cardinality = node.Cardinality;

            if (cardinality.IsRequired && count == 0)
            {
                var args = node.GetType().GetGenericArguments();
                var typeName = args.Length > 0 ? args[0].Name : node.GetType().Name;

                var error = new FlatFlowError(
                    lineNumber: 0,
                    category:   ErrorCategory.Sequence,
                    message:    $"Record type '{typeName}' is required but was not found in the file.",
                    rawLine:    string.Empty,
                    recordType: typeName);

                var action = _options.OnSequenceViolation?.Invoke(error) ?? ErrorAction.Throw;
                if (action == ErrorAction.Throw) throw new FlatFlowException(error);
                if (action == ErrorAction.Collect) result.AddError(error);
            }
        }
    }

    private void HandleUnknownRecord(string rawLine, long lineNumber, FileResult result)
    {
        var error = new FlatFlowError(
            lineNumber:   lineNumber,
            category:     ErrorCategory.UnknownRecord,
            message:      $"Line {lineNumber} matched no record type in the layout.",
            rawLine:      rawLine);

        var handler = _options.OnUnknownRecord;
        if (handler != null)
        {
            var action = handler(error);
            if (action == ErrorAction.Collect)
                result.AddError(error);
            else if (action == ErrorAction.Throw)
                throw new FlatFlowException(error);
            // ErrorAction.Skip — do nothing
        }
        else
        {
            // Default: throw
            throw new FlatFlowException(error);
        }
    }

    // -------------------------------------------------------------------------
    // Reflection-based dispatch helpers
    // -------------------------------------------------------------------------

    /// <summary>Calls IdentifyString(line) on a RecordLayoutNode&lt;T&gt; via reflection.</summary>
    private static bool IdentifyNode(object node, string line)
    {
        var method = node.GetType().GetMethod(
            "IdentifyString",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
            return false;
        return (bool)method.Invoke(node, new object[] { line })!;
    }

    /// <summary>Calls MapLine(rawLine) on a RecordLayoutNode&lt;T&gt; via reflection.</summary>
    private static object MapRecord(object node, string rawLine)
    {
        var method = node.GetType().GetMethod(
            "MapLine",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
            throw new FlatFlowException(
                $"MapLine method not found on node type {node.GetType().Name}.");
        return method.Invoke(node, new object[] { rawLine })!;
    }

    /// <summary>
    /// Calls FileResult.SetSingle&lt;T&gt;(record) via reflection.
    /// The record type T is taken from the mapped object's runtime type.
    /// </summary>
    private static void DispatchToFileResult(object node, object record, FileResult result)
    {
        var recordType = record.GetType();
        var method = typeof(FileResult)
            .GetMethod("SetSingle", BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(recordType);
        method.Invoke(result, new[] { record });
    }

    /// <summary>
    /// Calls GroupResult.AddSingle&lt;T&gt; or AddMany&lt;T&gt; based on node Cardinality.AllowMany.
    /// </summary>
    private static void DispatchToGroupResult(object node, object record, GroupResult group)
    {
        var recordType = record.GetType();
        var cardinality = (Cardinality)node.GetType()
            .GetProperty("Cardinality")!
            .GetValue(node)!;

        string methodName = cardinality.AllowMany ? "AddMany" : "AddSingle";
        var method = typeof(GroupResult)
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(recordType);
        method.Invoke(group, new[] { record });
    }

    // -------------------------------------------------------------------------
    // Streaming / flattened reads
    // -------------------------------------------------------------------------

    /// <summary>
    /// Streaming read — yields one <see cref="FlatEntry"/> per identified record.
    /// </summary>
    /// <remarks>
    /// Error semantics in streaming mode: <see cref="ErrorAction.Throw"/> throws immediately;
    /// <see cref="ErrorAction.Collect"/> and <see cref="ErrorAction.Skip"/> both skip the line
    /// silently, since there is no <see cref="FileResult"/> to accumulate errors into.
    /// </remarks>
    public IEnumerable<FlatEntry> ReadFlattened()
    {
        var allNodes = CollectAllRecordNodes(_layout.Nodes);
        long lineNum = 0;

        string? line;
        while ((line = _reader.ReadLine()) is not null)
        {
            lineNum++;
            if (string.IsNullOrWhiteSpace(line)) continue;

            bool identified = false;
            foreach (var (node, _) in allNodes)
            {
                if (!IdentifyNode(node, line)) continue;
                identified = true;

                object record;
                try { record = MapRecord(node, line); }
                catch (Exception ex)
                {
                    var error = new FlatFlowError(
                        lineNumber: lineNum,
                        category:   ErrorCategory.Conversion,
                        message:    ex.Message,
                        rawLine:    line,
                        innerException: ex);
                    var action = _options.OnRecordError?.Invoke(error) ?? ErrorAction.Throw;
                    if (action == ErrorAction.Throw) throw new FlatFlowException(error);
                    break; // Collect/Skip: silently skip this line
                }

                yield return CreateEntry(node, record, lineNum);
                break;
            }

            if (!identified)
            {
                var error = new FlatFlowError(
                    lineNumber: lineNum,
                    category:   ErrorCategory.UnknownRecord,
                    message:    $"Line {lineNum} matched no record type in the layout.",
                    rawLine:    line);
                var action = _options.OnUnknownRecord?.Invoke(error) ?? ErrorAction.Throw;
                if (action == ErrorAction.Throw) throw new FlatFlowException(error);
                // Collect/Skip: silently skip
            }
        }
    }

    private static FlatEntry CreateEntry(object node, object record, long lineNum)
    {
        var typeArg   = node.GetType().GetGenericArguments()[0];
        var entryType = typeof(FlatEntry<>).MakeGenericType(typeArg);
        return (FlatEntry)Activator.CreateInstance(entryType, record, lineNum)!;
    }

    /// <remarks>
    /// The underlying I/O is synchronous. <see cref="Task.Yield"/> yields the thread between
    /// entries for cooperative cancellation, but does not perform async stream reads.
    /// </remarks>
    public async IAsyncEnumerable<FlatEntry> ReadFlattenedAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var entry in ReadFlattened())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return entry;
            await Task.Yield();
        }
    }

    // -------------------------------------------------------------------------
    // IDisposable
    // -------------------------------------------------------------------------

    public void Dispose()
    {
        if (!_disposed)
        {
            _reader.Dispose();
            _disposed = true;
        }
    }
}
