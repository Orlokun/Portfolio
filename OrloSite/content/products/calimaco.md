---
title: "Calímaco: thousands of documents, one standard"
date: 2026-12-22T10:00:00+00:00
draft: false
author: "Orlando Guerrero"
tags:
  - Legal Tech
  - Document Review
  - Python
  - SQL
image: /images/products/calimaco/01-resumen-del-caso.webp
description: "An application for law firms that does the repetitive part of a document review with rules the firm itself writes, tests and approves, and leaves to people what actually needs judgment."
toc: true
badges:
  - "Legal Tech"
  - "Runs on-premise"
  - "Python"
  - "SQL"
---
When a client hands over its records for an investigation or a lawsuit, what arrives is a hard drive. Entire mailboxes, contracts, spreadsheets, board minutes, scans. Before anyone reads what matters, someone has to set aside what should not be reviewed: personal email, HR records, privileged communications with counsel, anything outside the period under investigation.

Done by hand, that first pass takes weeks. It also leaves a harder problem than time: showing afterwards that every document was held to the same standard.

Calímaco is an application for law firms that does the repetitive part with rules the firm itself writes, tests and approves, and leaves to people what actually needs judgment.

> The screens in this article show a made-up case. "Portuaria Lenga" does not exist, and the 1,286 files in the delivery were generated for this demonstration. The product is in Spanish, so the screens are too.

![A case summary in Calímaco: totals by status, the folders as the client delivered them and the active rule set](/images/products/calimaco/01-resumen-del-caso.webp)

## The delivery comes in as it arrived

You pick the folder and Calímaco reads all of it. It keeps the client's folder structure, so a reviewer still sees "Correo / Gerencia Comercial / 2025" exactly as it came. It extracts the text from PDF, Word, Excel, email and plain-text files, drops exact duplicates, and flags the scans and images that carry no text.

In the example, 1,286 files became 1,233 documents: 53 were exact copies of another file, and 57 had no text to read.

![The ingestion screen with its result: 1,233 documents ingested, 53 exact duplicates, 57 without a text layer and no damaged files](/images/products/calimaco/02-ingesta.webp)

## The firm writes the rules, case by case

Each case has its own rule set, in an order. A rule is built from conditions on what the document carries (sender, recipient, subject, text, folder, file type, date) and says what to do on a match: exclude as personal, exclude as HR, mark as privileged, or send to human review.

The rule in the image marks as privileged any email sent to or from outside counsel, and any document that declares itself covered by professional secrecy. Any one of the three conditions is enough.

Order matters: each document stops at the first rule that decides it. That is why the privilege rule goes first.

![The rule editor: the case's ordered list and, on the right, a rule with three conditions and the result of its trial run](/images/products/calimaco/03-reglas-y-ensayo.webp)

## Test it before you approve it

A new rule starts as a draft and decides nothing. Before approving it, you run a trial against the case: Calímaco says how many documents the rule matches and shows which ones, without changing any of them. In the example, 74 of 1,233.

The rule starts deciding only when someone with the authority to do so approves it. If it is edited later, it goes back to draft until it is approved again. Nothing filters documents without a person having signed off on it.

## When a condition is not enough

Some criteria do not fit in "contains" or "ends with". For those, the firm can write a short script, in SQL or Python, which goes through the same path: it is tested, approved, and only then can a rule use it.

The one in the image answers a specific question: did this email leave the company? It goes through the recipients and reports whether any of them is an outsider.

A Python script runs in a separate process with a time limit, and receives the document's content as data, never the file. Writing one does take someone who can program a few lines; testing and approving it does not.

![A seven-line Python script and its trial run: it matches 576 of 1,233 documents, without having changed any](/images/products/calimaco/04-script-python.webp)

## Run it, and see what each rule did

When the rule set runs, Calímaco reports how many documents each rule reached. In the example, 1,233 documents were evaluated. The rules decided 520, and 159 of those were sent to human review. The other 713 matched no rule and stay pending: what the rules cannot settle is not forced.

![The result of a run: 1,233 documents evaluated, 520 decided, 713 undecided, 159 sent to human review, with the detail rule by rule](/images/products/calimaco/05-ejecucion.webp)

## Every decision comes with an explanation

This is the part that matters most when someone asks, months later, why a document was left out.

The document list can be filtered by the rule that decided, to check everything one rule did in a single pass.

![The document list filtered by the rule that decided them, with folder, date and status for each](/images/products/calimaco/06-documentos-por-regla.webp)

And opening a document shows which rule decided it, on which of its conditions, and which other rules also matched it.

![An email open in the reader: on the right, the rule that marked it as privileged, the conditions that were met and another rule that also matched](/images/products/calimaco/07-lector-por-que.webp)

## A person decides what is uncertain

What the rules cannot settle with certainty goes to a review queue. There each document appears with its text and the reason it landed there, and the reviewer settles it with one click.

That decision is recorded and it stands: a later run of the rules does not undo it.

![The human review queue: the document, the reason it landed there and the four possible decisions](/images/products/calimaco/08-revision-humana.webp)

## The documents stay at the firm

Calímaco is installed on one of the firm's own computers. The originals, the extracted text and the database stay on that machine: no document is uploaded to an outside service. For material covered by professional secrecy, that is the condition for being able to use the tool at all.

There is also a design decision behind everything above. Calímaco decides with rules and scripts the firm wrote and approved, so every result can be traced back to a rule, a version and the person who approved it.

## What the firm gains

- **Lawyer time for what matters.** Rules set aside the obvious; people read what is uncertain and what is relevant.
- **One standard for the whole case.** The rule that was approved is the one applied to every document, from the first to the last.
- **An explanation for every document.** Which rule decided it, on which condition, and who approved that rule.
- **Control stays with the firm.** Nothing decides without approval, a person's decision is never overwritten, and the documents do not leave the machine.

If you would like to see Calímaco working on a test delivery, get in touch.
