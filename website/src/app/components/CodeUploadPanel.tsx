// AI contribution: Below 50% AI-generated
"use client";

import {
  useCallback,
  useRef,
  useState,
  type DragEvent,
  type FormEvent,
} from "react";
import { validateSubmissionArchive } from "@/shared/submission-archive";
import styles from "../(pages)/participant/participant.module.css";
import uploadStyles from "./CodeUploadPanel.module.css";

async function responseError(response: Response): Promise<string> {
  const body = await response.json().catch(() => null);
  return typeof body?.error === "string"
    ? body.error
    : "Could not upload the submission. Please try again.";
}

type CodeUploadPanelProps = {
  title?: string;
  description?: string;
  inputId?: string;
  inputLabel?: string;
  hint?: string;
  buttonLabel?: string;
  // Where the archive is posted. With null, the archive is only validated.
  endpoint?: string | null;
  unavailableMessage?: string;
  disabledMessage?: string;
};

export default function CodeUploadPanel({
  title = "Upload submission",
  description = "Upload your completed participant project as a ZIP archive.",
  inputId = "submission",
  inputLabel = "Project archive",
  hint = "ZIP files up to 8 MiB are accepted. A new upload replaces your previous submission.",
  buttonLabel = "Upload submission",
  endpoint = "/api/upload",
  unavailableMessage,
  disabledMessage,
}: CodeUploadPanelProps = {}) {
  const inputRef = useRef<HTMLInputElement>(null);
  const validationId = useRef(0);
  const [file, setFile] = useState<File | null>(null);
  const [validating, setValidating] = useState(false);
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const disabled = disabledMessage !== undefined;
  const inputDisabled = disabled || uploading || validating;

  // Validates the chosen file and keeps it as the pending upload, or shows the
  // validation error. Results from superseded selections are ignored.
  const selectFile = useCallback(async (selected: File | null) => {
    if (disabled) return;
    const currentValidation = ++validationId.current;
    setFile(null);
    setError(null);
    setSuccess(null);
    if (!selected) return;

    setValidating(true);
    const validation = await validateSubmissionArchive(selected);
    if (currentValidation !== validationId.current) return;

    setValidating(false);
    if (!validation.ok) {
      setError(validation.error);
      if (inputRef.current) inputRef.current.value = "";
      return;
    }
    setFile(selected);
  }, [disabled]);

  // Handles a file dropped on the dropzone by validating it like a picked file.
  function dropFile(event: DragEvent<HTMLLabelElement>) {
    event.preventDefault();
    setDragging(false);
    if (inputDisabled) return;
    void selectFile(event.dataTransfer.files[0] ?? null);
  }

  // Posts the pending file to the endpoint and shows either the success message
  // or the error returned by the server.
  const upload = useCallback(
    async (event: FormEvent<HTMLFormElement>) => {
      event.preventDefault();
      if (inputDisabled || !file || !endpoint) return;

      setUploading(true);
      setError(null);
      setSuccess(null);

      const formData = new FormData();
      formData.append("file", file);

      try {
        const response = await fetch(endpoint, {
          method: "POST",
          body: formData,
        });
        if (!response.ok) {
          setError(await responseError(response));
          return;
        }

        setSuccess(`${file.name} was uploaded successfully.`);
        setFile(null);
        if (inputRef.current) inputRef.current.value = "";
      } catch {
        setError(
          "Could not upload the submission. Check your connection and try again.",
        );
      } finally {
        setUploading(false);
      }
    },
    [file, endpoint, inputDisabled],
  );

  return (
    <section className={styles.card} aria-labelledby={`${inputId}-upload-title`}>
      <h2 className={styles.cardTitle} id={`${inputId}-upload-title`}>
        {title}
      </h2>
      <p className={styles.cardSub}>{description}</p>
      {disabled && (
        <p id={`${inputId}-upload-status`} className={styles.unavailable} role="status">
          {disabledMessage}
        </p>
      )}

      <form
        onSubmit={upload}
        aria-describedby={disabled ? `${inputId}-upload-status` : undefined}
      >
        <label
          className={`${uploadStyles.uploadDropzone} ${disabled ? uploadStyles.uploadDropzoneDisabled : dragging ? uploadStyles.uploadDropzoneActive : ""}`}
          htmlFor={`${inputId}-file`}
          onDragEnter={(event) => {
            event.preventDefault();
            if (!inputDisabled) setDragging(true);
          }}
          onDragOver={(event) => event.preventDefault()}
          onDragLeave={(event) => {
            if (!event.currentTarget.contains(event.relatedTarget as Node | null)) {
              setDragging(false);
            }
          }}
          onDrop={dropFile}
        >
          <span className={uploadStyles.uploadLabel}>{inputLabel}</span>
          {!disabled && (
            <span className={uploadStyles.uploadDropzoneText}>
              Drop a ZIP archive here or select a file
            </span>
          )}
          <input
            className={uploadStyles.uploadInput}
            ref={inputRef}
            id={`${inputId}-file`}
            name="file"
            aria-label={inputLabel}
            type="file"
            accept=".zip,application/zip,application/x-zip,application/x-zip-compressed"
            disabled={inputDisabled}
            onChange={(event) => void selectFile(event.target.files?.[0] ?? null)}
          />
        </label>
        {!disabled && file && <p className={uploadStyles.uploadSelection}>Selected: {file.name}</p>}
        <p className={uploadStyles.uploadDescription}>{hint}</p>
        {!endpoint && unavailableMessage && (
          <p className={uploadStyles.uploadDescription}>{unavailableMessage}</p>
        )}
        <button
          className={uploadStyles.uploadButton}
          type="submit"
          disabled={inputDisabled || !file || !endpoint}
        >
          {validating
            ? "Validating…"
            : uploading
              ? "Uploading…"
              : buttonLabel}
        </button>
      </form>

      <div className={uploadStyles.uploadFeedback} aria-live="polite">
        {error && <p className={uploadStyles.uploadError}>{error}</p>}
        {success && <p className={uploadStyles.uploadSuccess}>{success}</p>}
      </div>
    </section>
  );
}
