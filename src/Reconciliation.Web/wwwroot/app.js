const form = document.querySelector("#comparison");
const demo = document.querySelector("#demo");
const statusMessage = document.querySelector("#status");
const report = document.querySelector("#report");
const table = document.querySelector("#table-region");
const rows = document.querySelector("#rows");
const formatAmount = new Intl.NumberFormat("en-ZA", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

const statusLabels = {
  matched: "Matched",
  needsReview: "Needs review",
  statementOnly: "Statement only",
  ledgerOnly: "Ledger only",
};

form.addEventListener("submit", (event) => {
  event.preventDefault();
  compare(() => new FormData(form));
});

demo.addEventListener("click", () => compare(sampleFiles));

async function compare(getFormData) {
  const buttons = form.querySelectorAll("button");
  buttons.forEach((button) => { button.disabled = true; });
  report.hidden = true;
  statusMessage.classList.remove("error");
  statusMessage.textContent = "Comparing transactions…";

  try {
    const response = await fetch("api/reconcile", { method: "POST", body: await getFormData() });
    const result = await response.json().catch(() => ({}));
    if (!response.ok) {
      const errors = Object.entries(result.errors ?? {}).flatMap(([name, messages]) =>
        messages.map((message) => `Check the ${name === "statement" ? "bank statement" : "internal ledger"}. ${message}`));
      throw new Error(errors.join("\n") || result.detail || "Upload failed. Use two CSV files of up to 256 KiB each.");
    }

    renderReport(result);
    statusMessage.textContent = `Compared ${result.summary.statementRows} statement rows and ${result.summary.ledgerRows} ledger rows.`;
  } catch (error) {
    statusMessage.textContent = error.message;
    statusMessage.classList.add("error");
  } finally {
    buttons.forEach((button) => { button.disabled = false; });
  }
}

async function sampleFiles() {
  const formData = new FormData();
  const names = ["statement", "ledger"];
  const files = await Promise.all(names.map(async (name) => {
    const response = await fetch(`samples/${name}.csv`);
    if (!response.ok) {
      throw new Error("The sample files could not be loaded. Try uploading two CSV files.");
    }
    return response.blob();
  }));
  for (const [index, name] of names.entries()) {
    formData.append(name, files[index], `${name}.csv`);
  }
  return formData;
}

function renderReport({ summary, groups }) {
  document.querySelector("#matched-pairs").textContent = summary.matchedPairs;
  document.querySelector("#review-groups").textContent = summary.reviewGroups;
  document.querySelector("#statement-only").textContent = summary.statementOnlyRows;
  document.querySelector("#ledger-only").textContent = summary.ledgerOnlyRows;

  const fragment = document.createDocumentFragment();
  for (const group of groups) {
    const row = document.createElement("tr");
    addCell(row, group.date);
    addCell(row, formatAmount.format(group.amount), "amount");
    const result = addCell(row, statusLabels[group.status], "result");
    result.classList.add(group.status);
    addCell(row, formatTransactions(group.statement), "transaction");
    addCell(row, formatTransactions(group.ledger), "transaction");
    fragment.append(row);
  }
  rows.replaceChildren(fragment);
  table.hidden = groups.length === 0;
  document.querySelector("#empty-report").hidden = !table.hidden;
  report.hidden = false;
}

function addCell(row, text, className = "") {
  const cell = row.insertCell();
  cell.textContent = text;
  cell.className = className;
  return cell;
}

function formatTransactions(transactions) {
  return transactions.map(({ id, description }) => description ? `${id} · ${description}` : id).join("\n") || "None";
}
