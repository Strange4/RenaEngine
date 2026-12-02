// AI contribution: Below 50% AI-generated
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { zipFile } from "@/test-utils/zip";
import CodeUploadPanel from "./CodeUploadPanel";

const mockFetch = jest.fn();

beforeEach(() => {
  mockFetch.mockReset();
  global.fetch = mockFetch as unknown as typeof fetch;
});

describe("CodeUploadPanel", () => {
  it("requires an archive before uploading", () => {
    render(<CodeUploadPanel />);

    expect(
      screen.getByRole("button", { name: "Upload submission" }),
    ).toBeDisabled();
  });

  it("uploads the selected archive", async () => {
    mockFetch.mockResolvedValue({ ok: true });
    render(<CodeUploadPanel />);
    const file = zipFile(["main.ts"]);

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [file] },
    });
    const button = await screen.findByRole("button", {
      name: "Upload submission",
    });
    await waitFor(() => expect(button).toBeEnabled());
    fireEvent.click(button);

    await waitFor(() => expect(mockFetch).toHaveBeenCalledTimes(1));
    const [url, options] = mockFetch.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("/api/upload");
    expect(options.method).toBe("POST");
    expect(options.body).toBeInstanceOf(FormData);
    expect((options.body as FormData).get("file")).toBe(file);
    expect(
      await screen.findByText("agent.zip was uploaded successfully."),
    ).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Upload submission" }),
    ).toBeDisabled();
  });

  it("shows an error returned by the upload API", async () => {
    mockFetch.mockResolvedValue({
      ok: false,
      json: async () => ({ error: "Select a ZIP archive to upload" }),
    });
    render(<CodeUploadPanel />);
    const file = zipFile(["main.ts"]);

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [file] },
    });
    const button = await screen.findByRole("button", {
      name: "Upload submission",
    });
    await waitFor(() => expect(button).toBeEnabled());
    fireEvent.click(button);

    expect(
      await screen.findByText("Select a ZIP archive to upload"),
    ).toBeInTheDocument();
  });

  it("shows a fallback error when the upload API has no JSON error", async () => {
    mockFetch.mockResolvedValue({
      ok: false,
      json: async () => {
        throw new Error("not JSON");
      },
    });
    render(<CodeUploadPanel />);
    const input = screen.getByLabelText("Project archive");
    fireEvent.change(input, { target: { files: [zipFile(["main.ts"])] } });
    const button = await screen.findByRole("button", {
      name: "Upload submission",
    });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    expect(
      await screen.findByText("Could not upload the submission. Please try again."),
    ).toBeInTheDocument();
  });

  it("disables upload again when the selection is cleared", async () => {
    render(<CodeUploadPanel />);
    const file = zipFile(["main.ts"]);

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [file] },
    });
    const button = await screen.findByRole("button", {
      name: "Upload submission",
    });
    expect(button).toBeEnabled();

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [] },
    });
    await waitFor(() => expect(button).toBeDisabled());
  });

  it("shows a connection error when the request fails", async () => {
    mockFetch.mockRejectedValue(new Error("offline"));
    render(<CodeUploadPanel />);
    const file = zipFile(["main.ts"]);

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [file] },
    });
    const button = await screen.findByRole("button", {
      name: "Upload submission",
    });
    await waitFor(() => expect(button).toBeEnabled());
    fireEvent.click(button);

    expect(
      await screen.findByText(
        "Could not upload the submission. Check your connection and try again.",
      ),
    ).toBeInTheDocument();
  });

  it("rejects a non-ZIP file before sending it", async () => {
    render(<CodeUploadPanel />);
    const file = new File(["text"], "agent.txt", { type: "text/plain" });

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [file] },
    });

    expect(
      await screen.findByText("Select a ZIP archive to upload"),
    ).toBeInTheDocument();
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("rejects an archive without main.ts", async () => {
    render(<CodeUploadPanel />);

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [zipFile(["src/main.ts"])] },
    });

    expect(
      await screen.findByText(/Invalid ZIP structure/),
    ).toBeInTheDocument();
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("accepts a valid archive dropped on the dropzone", async () => {
    mockFetch.mockResolvedValue({ ok: true });
    render(<CodeUploadPanel />);
    const file = zipFile(["main.ts"]);
    const dropzone = screen
      .getByText("Drop a ZIP archive here or select a file")
      .closest("label");

    fireEvent.drop(dropzone!, { dataTransfer: { files: [file] } });

    expect(await screen.findByText("Selected: agent.zip")).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Upload submission" }),
    ).toBeEnabled();
  });

  it("shows drag feedback and safely ignores empty selections", () => {
    render(<CodeUploadPanel />);
    const dropzone = screen
      .getByText("Drop a ZIP archive here or select a file")
      .closest("label")!;

    fireEvent.dragEnter(dropzone);
    expect(dropzone.className).toContain("uploadDropzoneActive");
    fireEvent.dragOver(dropzone);
    fireEvent.dragLeave(dropzone, { relatedTarget: document.body });
    expect(dropzone.className).not.toContain("uploadDropzoneActive");

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [] },
    });
    fireEvent.submit(dropzone.closest("form")!);
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("blocks file selection, dropping, and form submission while disabled", async () => {
    const { rerender } = render(<CodeUploadPanel />);
    const input = screen.getByLabelText("Project archive");
    const button = screen.getByRole("button", { name: "Upload submission" });
    const dropzone = input.closest("label")!;

    fireEvent.change(input, { target: { files: [zipFile(["main.ts"])] } });
    await waitFor(() => expect(button).toBeEnabled());
    rerender(<CodeUploadPanel disabledMessage="Submissions are paused." />);

    expect(screen.getByRole("status")).toHaveTextContent("Submissions are paused.");
    expect(input).toBeDisabled();
    expect(button).toBeDisabled();
    fireEvent.dragEnter(dropzone);
    expect(dropzone.className).not.toContain("uploadDropzoneActive");
    fireEvent.drop(dropzone, { dataTransfer: { files: [zipFile(["main.ts"], "dropped.zip")] } });
    fireEvent.change(input, { target: { files: [zipFile(["main.ts"], "picked.zip")] } });
    fireEvent.submit(button.closest("form")!);
    expect(screen.queryByText(/Selected:/)).not.toBeInTheDocument();
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("ignores a drop while an upload is in progress", async () => {
    let finishUpload: ((response: { ok: boolean }) => void) | undefined;
    mockFetch.mockImplementation(
      () => new Promise((resolve) => (finishUpload = resolve)),
    );
    render(<CodeUploadPanel />);
    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [zipFile(["main.ts"])] },
    });
    const button = await screen.findByRole("button", {
      name: "Upload submission",
    });
    await waitFor(() => expect(button).toBeEnabled());
    fireEvent.click(button);
    expect(await screen.findByRole("button", { name: "Uploading…" })).toBeDisabled();

    const dropzone = screen
      .getByText("Drop a ZIP archive here or select a file")
      .closest("label")!;
    fireEvent.dragEnter(dropzone);
    fireEvent.drop(dropzone, {
      dataTransfer: { files: [zipFile(["main.ts"], "replacement.zip")] },
    });
    expect(screen.queryByText("Selected: replacement.zip")).not.toBeInTheDocument();

    finishUpload?.({ ok: true });
    expect(await screen.findByText("agent.zip was uploaded successfully.")).toBeInTheDocument();
  });

  it("uses the configured text and endpoint", async () => {
    mockFetch.mockResolvedValue({ ok: true });
    render(
      <CodeUploadPanel
        title="Upload test agent"
        description="Upload an official test agent."
        inputId="test-agent"
        inputLabel="Test agent archive"
        hint="ZIP files only."
        buttonLabel="Upload test agent"
        endpoint="/api/admin/test-agents"
      />,
    );

    expect(screen.getByRole("heading", { name: "Upload test agent" })).toBeInTheDocument();
    expect(screen.getByText("Upload an official test agent.")).toBeInTheDocument();
    expect(screen.getByText("ZIP files only.")).toBeInTheDocument();
    const input = screen.getByLabelText("Test agent archive");
    expect(input).toHaveAttribute("id", "test-agent-file");

    fireEvent.change(input, { target: { files: [zipFile(["main.ts"])] } });
    const button = await screen.findByRole("button", { name: "Upload test agent" });
    await waitFor(() => expect(button).toBeEnabled());
    fireEvent.click(button);

    await waitFor(() => expect(mockFetch).toHaveBeenCalledTimes(1));
    expect(mockFetch.mock.calls[0][0]).toBe("/api/admin/test-agents");
  });

  it("only validates the archive when there is no endpoint", async () => {
    render(
      <CodeUploadPanel
        endpoint={null}
        unavailableMessage="Uploading is not available yet."
      />,
    );

    expect(screen.getByText("Uploading is not available yet.")).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [zipFile(["main.ts"])] },
    });

    expect(await screen.findByText("Selected: agent.zip")).toBeInTheDocument();
    const button = screen.getByRole("button", { name: "Upload submission" });
    expect(button).toBeDisabled();
    fireEvent.submit(button.closest("form")!);
    expect(mockFetch).not.toHaveBeenCalled();
  });

  it("still rejects a non-ZIP file when there is no endpoint", async () => {
    render(<CodeUploadPanel endpoint={null} />);

    fireEvent.change(screen.getByLabelText("Project archive"), {
      target: { files: [new File(["text"], "agent.txt", { type: "text/plain" })] },
    });

    expect(await screen.findByText("Select a ZIP archive to upload")).toBeInTheDocument();
  });
});
