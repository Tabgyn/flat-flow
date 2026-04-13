using System.IO;
using System.Reflection;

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
        _reader  = new StreamReader(stream, leaveOpen: false);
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
                    object record = MapRecord(node, rawLine);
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

                    object record = MapRecord(node, rawLine);
                    DispatchToFileResult(node, record, result);
                }

                // Track record count for cardinality validation
                if (!recordCounts.ContainsKey(node)) recordCounts[node] = 0;
                recordCounts[node]++;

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
                // Use the RecordType property directly from RecordLayoutNode<T>
                var typeName = node.GetType()
                    .GetProperty("RecordType", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)
                    ?.GetValue(node) is Type t ? t.Name : node.GetType().Name;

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
