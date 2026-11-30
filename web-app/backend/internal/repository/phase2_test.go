package repository

import "testing"

func TestBuildPivotMatrix(t *testing.T) {
	sampleCells := []PivotCell{
		{RowKey: "信息部", ColKey: "笔记本电脑", Value: 12},
		{RowKey: "信息部", ColKey: "台式电脑", Value: 5},
		{RowKey: "财务部", ColKey: "笔记本电脑", Value: 8},
	}

	matrix := BuildPivotMatrix("department", "deviceType", "count", sampleCells)

	if matrix.GrandTotal != 25 {
		t.Fatalf("expected GrandTotal 25, got %v", matrix.GrandTotal)
	}
	if len(matrix.Columns) != 2 || len(matrix.Rows) != 2 {
		t.Fatalf("unexpected dimensions: cols=%d rows=%d", len(matrix.Columns), len(matrix.Rows))
	}
	if matrix.Rows[0].RowKey != "信息部" || matrix.Rows[0].Total != 17 {
		t.Fatalf("expected top row 信息部 with total 17, got %+v", matrix.Rows[0])
	}
	if matrix.ColTotals["笔记本电脑"] != 20 {
		t.Fatalf("expected 笔记本电脑 column total 20, got %v", matrix.ColTotals["笔记本电脑"])
	}
}

func TestParseKnowledgeSteps(t *testing.T) {
	raw := `[{"StepNo":1,"Title":"检查网线","Content":"确认指示灯常亮","Command":"ipconfig /all"}]`
	steps := parseKnowledgeSteps(raw)
	if len(steps) != 1 || steps[0].Title != "检查网线" || steps[0].Command != "ipconfig /all" {
		t.Fatalf("unexpected parsed steps: %+v", steps)
	}
	if emptySteps := parseKnowledgeSteps("invalid-json"); len(emptySteps) != 0 {
		t.Fatalf("expected empty slice on invalid json")
	}
}
