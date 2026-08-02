namespace WinAutomator.Api;

using System.Text.Json;
using WinAutomator.Contracts;

/// <summary>
/// Structured table acquisition. Source adapters return ExtractedTable; contract classes map its rows.
/// </summary>
public static class WinTable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static ExtractedTable ReadWeb(
        ChromiumTab tab,
        string cssSelector,
        bool visibleOnly = false,
        int maximumRows = 10000)
    {
        ArgumentNullException.ThrowIfNull(tab);
        string json = tab.EvaluateJson(BuildWebTableScript(cssSelector, visibleOnly, maximumRows));
        return CreateWebTable(json, tab.Title, tab.Url, cssSelector);
    }

    public static ExtractedTable ReadWeb(
        ChromiumFrame frame,
        string cssSelector,
        bool visibleOnly = false,
        int maximumRows = 10000)
    {
        ArgumentNullException.ThrowIfNull(frame);
        string json = frame.EvaluateJson(BuildWebTableScript(cssSelector, visibleOnly, maximumRows));
        return CreateWebTable(json, frame.Tab.Title, frame.Tab.Url, frame + " > " + cssSelector);
    }

    public static ExtractedTable ReadText(
        string text,
        TableTextOptions? options = null,
        string sourceName = "Text")
        => TableTextParser.Parse(text, options, sourceName);

    public static object ReadWebAs(
        ChromiumTab tab,
        string cssSelector,
        Type contractType,
        bool visibleOnly = false,
        int maximumRows = 10000)
        => TableContractService.TransformAll(
            contractType,
            ReadWeb(tab, cssSelector, visibleOnly, maximumRows));

    internal static string BuildWebTableScript(string cssSelector, bool visibleOnly, int maximumRows)
    {
        string selectorJson = JsonSerializer.Serialize(cssSelector ?? "");
        int limit = Math.Clamp(maximumRows, 1, 100000);
        string visibleJson = visibleOnly ? "true" : "false";
        return $$"""
            (() => {
              const selector = {{selectorJson}};
              const visibleOnly = {{visibleJson}};
              const maximumRows = {{limit}};
              const root = document.querySelector(selector);
              if (!root) throw new Error('Table element was not found: ' + selector);
              const visible = e => {
                if (!visibleOnly) return true;
                const r=e.getBoundingClientRect(); const s=getComputedStyle(e);
                return r.width>0 && r.height>0 && s.visibility!=='hidden' && s.display!=='none' && Number(s.opacity)!==0;
              };
              const clean = value => String(value ?? '').replace(/\s+/g,' ').trim();
              let rowElements=[];
              let nativeTable = root.tagName?.toLowerCase()==='table' ? root : root.querySelector(':scope > table');
              if (nativeTable) {
                rowElements=Array.from(nativeTable.rows || []).filter(visible);
              } else {
                rowElements=Array.from(root.querySelectorAll('[role="row"]')).filter(visible);
              }
              if (!rowElements.length) throw new Error('The selected element contains no table rows.');
              const matrix=[];
              const headerFlags=[];
              const evidence=[];
              for (let r=0; r<rowElements.length && r<maximumRows+10; r++) {
                const row=rowElements[r];
                matrix[r] ??=[];
                const cells=nativeTable
                  ? Array.from(row.cells || []).filter(visible)
                  : Array.from(row.querySelectorAll(':scope > [role="columnheader"], :scope > [role="gridcell"], :scope > [role="cell"]')).filter(visible);
                headerFlags[r]=cells.some(cell => cell.tagName?.toLowerCase()==='th' || cell.getAttribute('role')==='columnheader');
                evidence[r]=[];
                let c=0;
                for (const cell of cells) {
                  while (matrix[r][c] !== undefined) c++;
                  const value=clean(cell.innerText ?? cell.textContent ?? '');
                  const rowSpan=Math.max(1, Number(cell.rowSpan || cell.getAttribute('aria-rowspan') || 1));
                  const colSpan=Math.max(1, Number(cell.colSpan || cell.getAttribute('aria-colspan') || 1));
                  for (let rr=0; rr<rowSpan; rr++) {
                    matrix[r+rr] ??=[];
                    evidence[r+rr] ??=[];
                    for (let cc=0; cc<colSpan; cc++) {
                      matrix[r+rr][c+cc]=value;
                      evidence[r+rr][c+cc]=`DOM row ${r+1}, cell ${c+1}`;
                    }
                  }
                  c += colSpan;
                }
              }
              let headerRows=0;
              if (nativeTable?.tHead?.rows?.length) headerRows=nativeTable.tHead.rows.length;
              else if (headerFlags[0]) headerRows=1;
              const width=Math.max(0, ...matrix.map(row => row?.length || 0));
              let headers=[];
              if (headerRows>0) headers=Array.from({length:width},(_,i)=>clean(matrix[headerRows-1]?.[i]) || `Column${i+1}`);
              else headers=Array.from({length:width},(_,i)=>`Column${i+1}`);
              const rows=[];
              for (let r=headerRows; r<matrix.length && rows.length<maximumRows; r++) {
                const values=Array.from({length:width},(_,i)=>clean(matrix[r]?.[i]));
                if (values.every(value => !value)) continue;
                rows.push({ values, evidence: Array.from({length:width},(_,i)=>evidence[r]?.[i] || `DOM row ${r+1}, cell ${i+1}`) });
              }
              const declaredCount=Number(root.getAttribute('aria-rowcount') || nativeTable?.getAttribute('aria-rowcount') || 0);
              const warnings=[];
              if (rowElements.length>maximumRows) warnings.push(`Only the first ${maximumRows} rows were extracted.`);
              if (declaredCount>0 && declaredCount>rows.length+headerRows) warnings.push(`The table declares ${declaredCount} rows but only ${rows.length+headerRows} are present in the DOM; it may be virtualized.`);
              return { headers, rows, warnings, declaredRowCount: declaredCount };
            })()
            """;
    }

    private static ExtractedTable CreateWebTable(
        string json,
        string title,
        string url,
        string locator)
    {
        WebTablePayload payload = JsonSerializer.Deserialize<WebTablePayload>(json, JsonOptions)
            ?? throw new InvalidOperationException("Chromium returned an empty table result.");
        ExtractedTable table = new()
        {
            SourceKind = "Web DOM",
            SourceName = string.IsNullOrWhiteSpace(title) ? url : title,
            SourceLocator = locator + (string.IsNullOrWhiteSpace(url) ? "" : " @ " + url),
            Columns = payload.Headers ?? [],
            Warnings = payload.Warnings ?? []
        };
        for (int rowIndex = 0; rowIndex < (payload.Rows?.Count ?? 0); rowIndex++)
        {
            WebTableRowPayload sourceRow = payload.Rows![rowIndex];
            table.Rows.Add(new ExtractedTableRow
            {
                SourceEvidence = "DOM row " + (rowIndex + 1),
                Cells = (sourceRow.Values ?? []).Select((value, columnIndex) => new ExtractedTableCell
                {
                    Text = value ?? "",
                    RawText = value ?? "",
                    SourceEvidence = sourceRow.Evidence is not null && columnIndex < sourceRow.Evidence.Count
                        ? sourceRow.Evidence[columnIndex]
                        : "DOM row " + (rowIndex + 1) + ", cell " + (columnIndex + 1)
                }).ToList()
            });
        }

        table.Normalize();
        return table;
    }

    private sealed class WebTablePayload
    {
        public List<string>? Headers { get; set; }

        public List<WebTableRowPayload>? Rows { get; set; }

        public List<string>? Warnings { get; set; }

        public int DeclaredRowCount { get; set; }
    }

    private sealed class WebTableRowPayload
    {
        public List<string>? Values { get; set; }

        public List<string>? Evidence { get; set; }
    }
}
