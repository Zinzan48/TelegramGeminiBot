<!--
Template for operators of a TelegramGeminiBot instance. Telegram requires every bot to have a
privacy policy, and its default Standard Bot Privacy Policy does not allow passing messages to
third parties such as Google, so publish your own.

1. Replace every [BRACKETED] value and delete the options that do not match your settings.
2. Publish the result at a public URL.
3. Set that URL as BotProfiles:0:PrivacyPolicyUrl and in @BotFather.

This template is a starting point, not legal advice. Check it against the laws that apply to you
and your users.
-->

# Privacy policy for [BOT NAME] (@[bot_username])

Effective date: [YYYY-MM-DD]

This bot is run by [OPERATOR NAME] ("we"). It is an independent bot built on the open-source
TelegramGeminiBot software. It is not run by Telegram or Google, and neither of them endorses it.

## What we collect

When you send the bot a message it receives (a private message, or a group message that mentions
the bot), we process:

- the text of that message, and the caption of a photo or file you send with text;
- the chat ID of the conversation;
- in group chats, your first name (or your username if you have no first name), so the AI can
  tell group members apart;
- the time of the message.

We do not collect your phone number, contacts, location, or files.

## How we use it

We use your message to produce the bot's reply. To answer follow-up questions, the bot also sends
the most recent messages of the same chat along with it.

## Who receives it

Your message and the recent messages of the chat are sent to Google to generate the answer, through
[CHOOSE ONE AND DELETE THE OTHERS]:

- the Gemini API with a paid API key. Google's
  [Gemini API terms](https://ai.google.dev/gemini-api/terms) say Google does not use these prompts
  to improve its products. It keeps them for a limited time to detect abuse.
- the Gemini API with a free API key. Under Google's
  [Gemini API terms](https://ai.google.dev/gemini-api/terms), Google may use these prompts to
  improve its products, and human reviewers may read them. Do not send personal or sensitive
  information.
- Google Antigravity. See the [Antigravity terms](https://antigravity.google/terms/).

Telegram delivers the messages between you and the bot under the
[Telegram Privacy Policy](https://telegram.org/privacy). We do not sell your data or share it with
anyone else.

## How long we keep it

[CHOOSE ONE AND DELETE THE OTHER]

- We keep the last [20] messages of each chat on our own server so the bot can follow the
  conversation. Older messages are deleted automatically. Message text and names are stored
  encrypted (AES-256-GCM), and the key is kept separately from the database.
- We do not store your messages. Each message is forgotten once the reply is sent.

## Deleting your data

Send /reset to delete the stored messages of the current chat. In a group, only group admins can
use /reset. To have your own messages deleted from a group's history, or to ask for a copy of what
we store about you, contact us at [CONTACT EMAIL OR TELEGRAM USERNAME]. We answer within 30 days.

## Changes

If we change this policy, we will update the effective date above. If the change affects who
receives your messages, we will also announce it in the bot.

## Contact

[OPERATOR NAME], [CONTACT EMAIL OR TELEGRAM USERNAME]
