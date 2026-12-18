import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { StatusDot } from "@/components/StatusDot";

describe("StatusDot", () => {
  it("labels each status for screen readers", () => {
    render(<StatusDot status="operational" />);
    expect(screen.getByLabelText("Operational")).toBeInTheDocument();
  });

  it("renders the paused icon when paused, regardless of status", () => {
    render(<StatusDot status="down" paused />);
    expect(screen.getByLabelText("Paused")).toBeInTheDocument();
    expect(screen.queryByLabelText("Down")).not.toBeInTheDocument();
  });

  it("colors the dot by status", () => {
    render(<StatusDot status="degraded" />);
    // The inline style, not toHaveStyle: jsdom resolves var() in computed
    // styles, and the test document defines no theme tokens.
    expect(screen.getByLabelText("Degraded").style.backgroundColor).toBe("var(--color-warning)");
  });
});
