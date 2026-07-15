// ── Email ─────────────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   EmailService.cs
//     Implements the application's email-sending interface.
//     Sends transactional email (low-stock alerts, order confirmations, etc.)
//     via SMTP or a cloud provider (SendGrid, Mailgun, Azure Communication).
//
//   EmailSettings.cs
//     Strongly-typed options class:
//     { "EmailSettings": { "Host": "...", "Port": 587, "User": "...", "Password": "...",
//                          "SenderEmail": "...", "SenderName": "..." } }
//
//   Templates/ (sub-folder)
//     Razor or plain-text email templates rendered server-side before sending.
//
// Dependencies added when this folder is implemented:
//   MailKit   — cross-platform SMTP client with TLS support
//   MimeKit   — MIME message builder (brought in by MailKit)

namespace InventoryManagement.Infrastructure.Email;
