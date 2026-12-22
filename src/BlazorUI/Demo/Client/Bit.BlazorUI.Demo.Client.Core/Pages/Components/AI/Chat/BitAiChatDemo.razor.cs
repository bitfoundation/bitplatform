using Bit.BlazorUI.Demo.Client.Core.Services.AI;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.AI.Chat;

public partial class BitAiChatDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AllowAttachments",
            Type = "bool",
            DefaultValue = "true",
            Description = "Offers attachments in the composer: files picked with its button, pasted or dropped onto it, up to MaxAttachmentSize each.",
        },
        new()
        {
            Name = "AllowDictation",
            Type = "bool",
            DefaultValue = "false",
            Description = "Offers dictation in the composer: a microphone button that transcribes speech into the text, shown only where the browser can recognize speech.",
        },
        new()
        {
            Name = "AllowReadAloud",
            Type = "bool",
            DefaultValue = "false",
            Description = "Offers a \"Read aloud\" action under each reply, which reads it through the app's text-to-speech - the Synthesizer, or an IBitAiTextToSpeech registered through AddBitBlazorUIAIServices(ai => ai.UseTextToSpeech<T>()); with neither, nothing is offered. The speech plays in the browser and the same button stops it; a dictation silences it while the microphone is open. The chat cascades the BitAiReadAloud driving it to everything inside it.",
            LinkType = LinkType.Link,
            Href = "/components/ai/messageactions#read-aloud",
        },
        new()
        {
            Name = "AttachmentUploader",
            Type = "Func<BitAiAttachment, IProgress<double>, CancellationToken, Task<BitAiAttachment>>?",
            DefaultValue = "null",
            Description = "Uploads each file as the composer stages it, showing the progress on its chip, and returns the attachment to send in its place. A file still uploading, or whose upload failed, holds the send back.",
            LinkType = LinkType.Link,
            Href = "/components/ai/promptinput",
        },
        new()
        {
            Name = "Classes",
            Type = "BitAiChatClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the chat.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Commands",
            Type = "IReadOnlyList<BitAiSlashCommand>?",
            DefaultValue = "null",
            Description = "The commands offered when the user types a forward slash in the composer. A command either inserts its Template into the text or runs its Handler.",
            LinkType = LinkType.Link,
            Href = "/components/ai/promptinput#slash-command",
        },
        new()
        {
            Name = "ComposerHintTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "A hint rendered under the composer, such as the keys that send.",
        },
        new()
        {
            Name = "ComposerPrefixTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content placed before the text of the composer, such as a model picker.",
        },
        new()
        {
            Name = "ComposerSuffixTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content placed beside the send button of the composer.",
        },
        new()
        {
            Name = "ComposerTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content that replaces the whole composer. Whatever it holds submits through the session (ActiveSession) itself.",
        },
        new()
        {
            Name = "Conversation",
            Type = "BitAiConversation?",
            DefaultValue = "null",
            Description = "The conversation to show, such as one restored from history. Used only when no Session is supplied - a supplied session owns its own conversation. Passing another one switches the chat to it: the session the chat created for the old one is replaced.",
            LinkType = LinkType.Link,
            Href = "/components/ai/messagelist#conversation",
        },
        new()
        {
            Name = "DraftKey",
            Type = "string?",
            DefaultValue = "null",
            Description = "A key under which the unsent text of the composer is kept in the session storage of the browser, so it survives a reload or a dropped circuit; drafts are not kept while it is null. Handed to the built-in composer as its DraftKey (a ComposerTemplate keeps its own drafts). Use a key naming the conversation and the user, such as $\"chat-{userId}-{conversationId}\", so drafts neither bleed between conversations nor reach the next person to sign in on the same browser. When the key changes, the text and the files staged under the old key stay with it and come back with it, and the draft kept under the new key is shown; a key set where there was none, or changed while a submission is in flight (a conversation named once it is created), keeps what the composer holds.",
        },
        new()
        {
            Name = "EmptyDescription",
            Type = "string?",
            DefaultValue = "null",
            Description = "The supporting line of the empty state. Defaults to the EmptyDescription of the string table (\"Ask a question to get started.\").",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content that replaces the empty state (and with it EmptyTitle, EmptyDescription and Suggestions) while the conversation has no message to show - the system messages it hides do not count.",
        },
        new()
        {
            Name = "EmptyTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The heading of the empty state. Defaults to the EmptyTitle of the string table (\"How can I help?\").",
        },
        new()
        {
            Name = "FooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content below the composer, outside the scroll area, such as a disclaimer.",
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content above the transcript, outside the scroll area, such as a title bar.",
        },
        new()
        {
            Name = "HideSystemMessages",
            Type = "bool",
            DefaultValue = "true",
            Description = "Hides the system (and developer) messages from the transcript. Turned off, they are shown as a centered note.",
        },
        new()
        {
            Name = "KeepReadingAloud",
            Type = "bool",
            DefaultValue = "false",
            Description = "Goes on reading each reply that finishes after the one a reading was started on, until the reading is stopped. Only used when AllowReadAloud is on.",
        },
        new()
        {
            Name = "ListFooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content at the bottom of the scroll area, below the last message.",
        },
        new()
        {
            Name = "ListHeaderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content at the top of the scroll area, above the first message. Past BitAiUiOptions.VirtualizeThreshold messages it is drawn once the reader has scrolled up to the first message, along with it.",
        },
        new()
        {
            Name = "MaxAttachmentSize",
            Type = "long",
            DefaultValue = "10485760",
            Description = "The largest file the composer will stage, in bytes (10 MB by default). A larger one is turned away, the user is told, and OnAttachmentRejected is raised.",
        },
        new()
        {
            Name = "Mentions",
            Type = "IReadOnlyList<BitAiMentionItem>?",
            DefaultValue = "null",
            Description = "The items offered when the user types an at sign in the composer: files, people or data sources the application resolves by their Id later. A chosen one is inserted as @Label.",
            LinkType = LinkType.Link,
            Href = "/components/ai/promptinput#mention-item",
        },
        new()
        {
            Name = "MessageActionsTemplate",
            Type = "RenderFragment<BitAiMessage>?",
            DefaultValue = "null",
            Description = "The buttons of the app appended to the actions of each message, given the message: after copy, regenerate and feedback under a reply, after copy and edit beside a user message.",
        },
        new()
        {
            Name = "MessageTemplate",
            Type = "RenderFragment<BitAiMessage>?",
            DefaultValue = "null",
            Description = "The template that replaces how a message is rendered. It is keyed by the message and adds no element of its own; render a BitAiChatMessage inside it to keep the built-in streaming, parts and actions.",
            LinkType = LinkType.Link,
            Href = "/components/ai/chatmessage#message",
        },
        new()
        {
            Name = "OnAttachmentRejected",
            Type = "EventCallback<BitAiAttachmentRejection>",
            DefaultValue = "",
            Description = "The callback for each file the composer turns away (too large, of a type it does not take, one too many). The user is told either way; this is the same information for the application.",
            LinkType = LinkType.Link,
            Href = "/components/ai/promptinput#attachment-rejection",
        },
        new()
        {
            Name = "OnCitationClick",
            Type = "EventCallback<BitAiCitation>",
            DefaultValue = "",
            Description = "The callback for when the user activates a numbered citation in a reply.",
            LinkType = LinkType.Link,
            Href = "/components/ai/citationmarker#citation",
        },
        new()
        {
            Name = "OnDictationError",
            Type = "EventCallback<string>",
            DefaultValue = "",
            Description = "The callback for a dictation of the composer that fails, with the name of what failed (not-allowed when the microphone is refused, audio-capture when there is none, ...). The user is told either way; this is the same information for the application. Only raised when AllowDictation is on.",
            LinkType = LinkType.Link,
            Href = "/components/ai/voiceinput",
        },
        new()
        {
            Name = "OnFeedback",
            Type = "EventCallback<BitAiMessageFeedback>",
            DefaultValue = "",
            Description = "The callback for when the user records feedback on a reply (thumbs up or down, or withdrawn), so a host can persist it. The message's Feedback is already updated when it is raised.",
            LinkType = LinkType.Link,
            Href = "/components/ai/chatmessage#message-feedback",
        },
        new()
        {
            Name = "OnSourceClick",
            Type = "EventCallback<BitAiCitationSource>",
            DefaultValue = "",
            Description = "The callback for when the user activates a source card in the list of sources under a reply.",
            LinkType = LinkType.Link,
            Href = "/components/ai/sourcecard#citation-source",
        },
        new()
        {
            Name = "OnSubmit",
            Type = "EventCallback<BitAiPromptSubmission>",
            DefaultValue = "",
            Description = "The callback for when the user submits (the composer, a suggestion, or a follow-up offered under the newest reply). Handle it to submit yourself - after uploading the attachments, or adding context to the text - through the session; leave it unset and the chat submits to the session. A handler that could not send the prompt calls Reject on the submission, and the composer puts the text and the attachments back.",
            LinkType = LinkType.Link,
            Href = "/components/ai/promptinput#prompt-submission",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The placeholder of the composer, which is also its accessible name. Defaults to the PromptPlaceholder of the string table (\"Send a message...\").",
        },
        new()
        {
            Name = "ReadAloudLanguage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The language the replies are read aloud in, as a BCP 47 language tag such as en-US, handed to the IBitAiTextToSpeech service; null leaves it to the service. A Synthesizer reads the language it wants itself. Only used when AllowReadAloud is on.",
        },
        new()
        {
            Name = "Services",
            Type = "BitAiServices?",
            DefaultValue = "null",
            Description = "What AddBitBlazorUIAIServices would register, handed over on the page - for an app that registers nothing of the package at startup, such as one that lazy-loads it. Cascaded to everything inside the chat, which reads each service it sets ahead of the registered one; its Transport is what a chat handed no Session creates its own over.",
            LinkType = LinkType.Link,
            Href = "#ai-services",
        },
        new()
        {
            Name = "Session",
            Type = "BitAiChatSession?",
            DefaultValue = "null",
            Description = "The session to drive. When unset, the chat creates one - over the Transport of its Services (or cascaded ones), else through the registered BitAiChatSessionFactory, else over the registered IBitAiTransport, else - with nothing to talk to - one that answers every prompt with an error, logging a warning once; it disposes it with itself; a supplied session belongs to the page, which disposes it.",
            LinkType = LinkType.Link,
            Href = "#chat-session",
        },
        new()
        {
            Name = "SessionOptions",
            Type = "BitAiChatSessionOptions?",
            DefaultValue = "null",
            Description = "The settings of a session this component creates. Ignored when a Session is supplied, which carries its own. Left null, the defaults configured with AddBitBlazorUIAIServices (ai.ConfigureSessions) apply. Options that name no Strings take the ones of the UI options in force, and SmoothStreaming off in those options drops their Pacing.",
            LinkType = LinkType.Link,
            Href = "#session-options",
        },
        new()
        {
            Name = "Styles",
            Type = "BitAiChatClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the chat.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Suggestions",
            Type = "IReadOnlyList<string>?",
            DefaultValue = "null",
            Description = "The example prompts offered in the empty state. A tap submits one as it is.",
        },
        new()
        {
            Name = "Synthesizer",
            Type = "Func<BitAiMessage, CancellationToken, Task<BitAiSpeechAudio?>>?",
            DefaultValue = "null",
            Description = "The app's text-to-speech the replies are read aloud through, given the reply - its text (GetText(), Markdown) and whatever else the service needs of it, such as a signature it carries - and a token cancelled when the reading is stopped; it returns the audio to play (BitAiSpeechAudio.FromStream, FromBytes or FromUrl), or null when there is nothing to read. When null, an IBitAiTextToSpeech registered through AddBitBlazorUIAIServices is used, if there is one.",
        },
        new()
        {
            Name = "Transcriber",
            Type = "Func<Stream, string, CancellationToken, Task<string?>>?",
            DefaultValue = "null",
            Description = "The app's speech-to-text the composer's dictation transcribes a recording of the microphone with, in place of the speech recognition of the browser - which also makes dictation work where the browser has none. When null, an IBitAiSpeechToText registered through AddBitBlazorUIAIServices is used, if there is one. Only used when AllowDictation is on.",
            LinkType = LinkType.Link,
            Href = "/components/ai/voiceinput#example8",
        },
        new()
        {
            Name = "UiOptions",
            Type = "BitAiUiOptions?",
            DefaultValue = "null",
            Description = "The presentation settings of everything inside this chat (the string table, the render interval, what a message shows), in place of the ones a BitAiOptionsProvider cascades or AddBitBlazorUIAIServices registers - a whole record, not merged with them. A session the chat creates follows them too: its errors are worded in their Strings, and with SmoothStreaming off its text is not paced.",
            LinkType = LinkType.Link,
            Href = "/components/ai/optionsprovider#ui-options",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "ActiveSession",
            Type = "BitAiChatSession",
            DefaultValue = "",
            Description = "The session in use, whether supplied through Session or created by the chat. Reading it before the first render creates the chat's own session.",
            LinkType = LinkType.Link,
            Href = "#chat-session",
        },
        new()
        {
            Name = "ActiveConversation",
            Type = "BitAiConversation",
            DefaultValue = "",
            Description = "The conversation in use, the one of ActiveSession.",
            LinkType = LinkType.Link,
            Href = "/components/ai/messagelist#conversation",
        },
        new()
        {
            Name = "ReadAloud",
            Type = "BitAiReadAloud?",
            DefaultValue = "null",
            Description = "What reads the replies aloud, while AllowReadAloud is on and there is a text-to-speech to read through.",
            LinkType = LinkType.Link,
            Href = "/components/ai/messageactions#read-aloud",
        },
        new()
        {
            Name = "FocusComposerAsync",
            Type = "ValueTask",
            DefaultValue = "",
            Description = "Puts the caret in the composer. Does nothing when a ComposerTemplate replaces it.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-AiChat-background", DefaultValue = "var(--bit-clr-bg-pri)", Description = "Background of the chat, which the footer fades the last lines of the transcript into." },
        new() { Name = "--bit-AiChat-max-width", DefaultValue = "spacing(92)", Description = "Width the composer stops growing at. Set --bit-AiMessageList-max-width to the same value to keep it lined up with the column of messages." },
        new() { Name = "--bit-AiChat-footer-padding", DefaultValue = "0 spacing(2) spacing(2), 0 spacing(1.5) spacing(1.5) on a phone", Description = "Inset of the footer around the composer." },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitAiChatClassStyles",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitAiChat."
                },
                new()
                {
                    Name = "MessageList",
                    Type = "BitAiMessageListClassStyles?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the BitAiMessageList (the transcript) of the BitAiChat.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/messagelist#class-styles"
                },
                new()
                {
                    Name = "EmptyState",
                    Type = "BitAiEmptyStateClassStyles?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the BitAiEmptyState of the BitAiChat.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/emptystate#class-styles"
                },
                new()
                {
                    Name = "Footer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the footer of the BitAiChat, which holds the composer."
                },
                new()
                {
                    Name = "FooterColumn",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the column inside the footer of the BitAiChat, which lines the composer up with the messages above it."
                },
                new()
                {
                    Name = "ScrollToLatest",
                    Type = "BitAiScrollToLatestClassStyles?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the BitAiScrollToLatest of the BitAiChat.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/scrolltolatest#class-styles"
                }
            ]
        },
        new()
        {
            Id = "ai-services",
            Title = "BitAiServices",
            Description = "What AddBitBlazorUIAIServices would register, handed to the AI components on the page instead: through the chat's Services, or a CascadingValue of it around any AI component. Each service set here is read ahead of the registered one; one left unset falls back to the registered one, else to the built-in behaviour.",
            Parameters =
            [
                new()
                {
                    Name = "Transport",
                    Type = "IBitAiTransport?",
                    DefaultValue = "null",
                    Description = "The transport a chat handed no Session creates its session over (UseTransport). That session follows the chat's SessionOptions and UiOptions."
                },
                new()
                {
                    Name = "Tools",
                    Type = "IBitAiToolRegistry?",
                    DefaultValue = "null",
                    Description = "The tools a session the chat creates may run (AddTool), and the ones a tool call's card takes its title and icon from until the session puts a definition on the call."
                },
                new()
                {
                    Name = "ApprovalPolicy",
                    Type = "IBitAiToolApprovalPolicy?",
                    DefaultValue = "null",
                    Description = "What decides which calls of a session the chat creates need a human decision (UseApprovalPolicy)."
                },
                new()
                {
                    Name = "Renderers",
                    Type = "BitAiRendererRegistry?",
                    DefaultValue = "null",
                    Description = "The renderers (ConfigureRenderers). A CascadingValue of a BitAiRendererRegistry nearer the component still wins over it."
                },
                new()
                {
                    Name = "GenerativeUi",
                    Type = "IBitAiGenerativeUiRegistry?",
                    DefaultValue = "null",
                    Description = "The components a model may name in a generative UI part (ConfigureGenerativeUi)."
                },
                new()
                {
                    Name = "ModelCatalog",
                    Type = "IBitAiModelCatalog?",
                    DefaultValue = "null",
                    Description = "The models (AddModels): what a BitAiModelSelector handed no Models or Catalog offers, and the names a reply's metadata shows its model by."
                },
                new()
                {
                    Name = "TextToSpeech",
                    Type = "IBitAiTextToSpeech?",
                    DefaultValue = "null",
                    Description = "What the replies are read aloud through when the chat is handed no Synthesizer (UseTextToSpeech)."
                },
                new()
                {
                    Name = "SpeechToText",
                    Type = "IBitAiSpeechToText?",
                    DefaultValue = "null",
                    Description = "What the composer's dictation transcribes through when handed no Transcriber (UseSpeechToText)."
                }
            ]
        },
        new()
        {
            Id = "chat-session",
            Title = "BitAiChatSession",
            Description = "Drives one conversation: submission, streaming, tool execution, approval, cancellation, retry and regeneration. Create one with the injected BitAiChatSessionFactory (Create(conversation, options)), which brings the registered transport, tools and approval policy, or with new BitAiChatSession(transport, conversation, options, ...). Submitting while a turn is in flight is a no-op. Dispose it (DisposeAsync) when the page goes: that cancels the turn in flight and detaches every handler.",
            Parameters =
            [
                new()
                {
                    Name = "Conversation",
                    Type = "BitAiConversation",
                    DefaultValue = "",
                    Description = "The conversation this session drives, given to its constructor or created with it.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/messagelist#conversation"
                },
                new()
                {
                    Name = "Options",
                    Type = "BitAiChatSessionOptions",
                    DefaultValue = "new()",
                    Description = "The settings in force, given to its constructor. It is settable - assign a changed copy (session.Options with { ... }) - and each turn reads the ones in force as it starts.",
                    LinkType = LinkType.Link,
                    Href = "#session-options"
                },
                new()
                {
                    Name = "Processor",
                    Type = "BitAiConversationStreamProcessor",
                    DefaultValue = "",
                    Description = "The reducer that applies the events of the transport to the conversation: it turns them into parts, tool calls, artifacts and agent steps. Its EventApplied event is raised for every event once it is applied, which suits logging and tracing."
                },
                new()
                {
                    Name = "Strings",
                    Type = "BitAiStrings",
                    DefaultValue = "BitAiStrings.Default",
                    Description = "The text of the errors the session writes itself: the Strings of its Options, else BitAiStrings.Default.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/optionsprovider#strings"
                },
                new()
                {
                    Name = "IsGenerating",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "True while a turn is in flight."
                },
                new()
                {
                    Name = "LastError",
                    Type = "BitAiError?",
                    DefaultValue = "null",
                    Description = "The failure of the last turn, cleared when a new turn starts.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/errorview#error"
                },
                new()
                {
                    Name = "SubmitAsync(text, attachments?, cancellationToken?)",
                    Type = "Task<BitAiMessage?>",
                    DefaultValue = "",
                    Description = "Appends a user message (the text may be empty when attachments carry the request) and generates a reply. Returns the assistant message, or null when a turn was already running - unless the options say InterruptOnSubmit, which stops that turn and answers this prompt in its place."
                },
                new()
                {
                    Name = "RegenerateAsync(messageId?, cancellationToken?)",
                    Type = "Task<BitAiMessage?>",
                    DefaultValue = "",
                    Description = "Regenerates an assistant message - the most recent one when no id is given - discarding it and everything after it. Returns the new assistant message, or null when there was no assistant message to regenerate or a turn was already running."
                },
                new()
                {
                    Name = "RetryAsync(cancellationToken?)",
                    Type = "Task<BitAiMessage?>",
                    DefaultValue = "",
                    Description = "Retries the last turn after a failure: the failed assistant message is removed and the user message before it is answered again. Returns null when the conversation is empty or a turn was already running."
                },
                new()
                {
                    Name = "EditAsync(messageId, text, cancellationToken?)",
                    Type = "Task<BitAiMessage?>",
                    DefaultValue = "",
                    Description = "Replaces the text of a user message and regenerates everything after it. Returns null when no user message of that id was found or a turn was already running."
                },
                new()
                {
                    Name = "Stop()",
                    Type = "void",
                    DefaultValue = "",
                    Description = "Stops the current turn. The partial answer is kept and marked cancelled. Safe to call from any thread, and a no-op with no turn in flight."
                },
                new()
                {
                    Name = "Approve(toolCallId, decision)",
                    Type = "bool",
                    DefaultValue = "",
                    Description = "Records a human decision (a BitAiApprovalDecision) on a tool call that is waiting for one. Returns false, changing nothing, when no call of that id is waiting - it has run, been decided or been cancelled, or is not known. A decision on a call the session does not run itself (ExecuteTools off, or no tool of that name registered) is sent on to a transport that implements IBitAiApprovalTransport, for its server to go on; one that cannot be sent ends the call as failed. A call whose AllowApproveAlways is false records ApprovedAlways as Approved.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/toolapproval#approval-decision-enum"
                },
                new()
                {
                    Name = "RespondToAgentAsync(runId, answer, cancellationToken?)",
                    Type = "Task<BitAiMessage?>",
                    DefaultValue = "",
                    Description = "Answers a question an agent run is blocked on (appended as a user message), then continues the turn. Returns null when that run was not waiting for input or a turn was already running.",
                    LinkType = LinkType.Link,
                    Href = "/components/ai/agentrunview"
                },
                new()
                {
                    Name = "StateChanged",
                    Type = "event Action?",
                    DefaultValue = "",
                    Description = "Raised whenever anything the UI cares about changes. Coarse by design and raised from whatever thread the stream is on: marshal it with InvokeAsync, and coalesce the renders it asks for."
                },
                new()
                {
                    Name = "TurnCompleted",
                    Type = "event Action<BitAiMessage>?",
                    DefaultValue = "",
                    Description = "Raised when a turn ends, successfully or not, with its assistant message."
                },
                new()
                {
                    Name = "ApprovalRequested",
                    Type = "event Action<BitAiToolCallPart>?",
                    DefaultValue = "",
                    Description = "Raised when a tool call needs a human decision."
                },
                new()
                {
                    Name = "ApprovalDecided",
                    Type = "event Action<BitAiToolCallPart, BitAiApprovalDecision>?",
                    DefaultValue = "",
                    Description = "Raised after Approve has recorded a decision, with the call and the decision as recorded - whoever runs the call. For an app that delivers the decisions to its server some other way than an IBitAiApprovalTransport, or records them."
                },
                new()
                {
                    Name = "DisposeAsync()",
                    Type = "ValueTask",
                    DefaultValue = "",
                    Description = "Ends the session: cancels the turn in flight and any decision it waits for, and detaches every handler, so no event is raised after it. A session the page created is the page's to dispose; one a BitAiChat created, the chat disposes."
                }
            ]
        },
        new()
        {
            Id = "session-options",
            Title = "BitAiChatSessionOptions",
            Description = "The settings of a BitAiChatSession, an immutable record. Every one has a defensible default: tools execute automatically, destructive ones ask first, and a runaway tool loop is bounded. AddBitBlazorUIAIServices sets the defaults of the sessions its factory creates (ai.ConfigureSessions).",
            Parameters =
            [
                new()
                {
                    Name = "AutoTitle",
                    Type = "bool",
                    DefaultValue = "true",
                    Description = "Derives the title of the conversation from the first user message when it has none."
                },
                new()
                {
                    Name = "CatchTransportExceptions",
                    Type = "bool",
                    DefaultValue = "true",
                    Description = "Whether a failed turn only leaves a retryable error on the assistant message, rather than throwing. Either way the message ends failed with the error on it; turned off, the exception also reaches the caller of the turn (SubmitAsync and the rest)."
                },
                new()
                {
                    Name = "ExecuteTools",
                    Type = "bool",
                    DefaultValue = "true",
                    Description = "Executes the tool calls of the model in the session. Turn it off when the transport runs the tools on the server and only reports them as events - with their presentation on BitAiToolCallStartedEvent.Definition, and the decisions on the calls its server holds for approval sent back through IBitAiApprovalTransport."
                },
                new()
                {
                    Name = "InterruptOnSubmit",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "Whether a prompt submitted while a turn is in flight stops that turn and is answered in its place, rather than being turned away. The stopped reply keeps what it had said, marked cancelled. A BitAiPromptInput driven by the session follows it: while a turn is in flight its button sends the text typed (and stops the turn when there is none), and Enter sends."
                },
                new()
                {
                    Name = "MaxToolRoundtrips",
                    Type = "int",
                    DefaultValue = "10",
                    Description = "How many times the session feeds tool results back and asks the model again in one turn - the bound that keeps a model calling tools in a loop from spending without end."
                },
                new()
                {
                    Name = "Pacing",
                    Type = "BitAiTextPacingOptions?",
                    DefaultValue = "BitAiTextPacingOptions.Default",
                    Description = "Evens out bursty text output so it renders at a steady rate. Null renders the deltas exactly as the transport produces them; contradicting settings throw when the options are built."
                },
                new()
                {
                    Name = "RequestOptions",
                    Type = "BitAiRequestOptions?",
                    DefaultValue = "null",
                    Description = "The generation settings (the model, the temperature, the token limit, ...) passed to the transport on every request."
                },
                new()
                {
                    Name = "Strings",
                    Type = "BitAiStrings?",
                    DefaultValue = "null",
                    Description = "The text of the errors the session writes itself: a stopped or timed-out turn, a declined tool call, the tool loop limit. Null uses the strings of the UI options in force where the session is created by the factory or a BitAiChat, else BitAiStrings.Default."
                },
                new()
                {
                    Name = "Timeout",
                    Type = "TimeSpan?",
                    DefaultValue = "null",
                    Description = "How long to wait for the whole turn, tool round trips included. Null sets no limit beyond what the transport enforces."
                },
                new()
                {
                    Name = "ToolResultHoldTime",
                    Type = "TimeSpan",
                    DefaultValue = "10 seconds",
                    Description = "How long a tool result the transport reports ahead of the call it answers is held for that call to start. A call that starts in time is given the result and is not run again; when none has, the result is dropped, leaving an error part (code orphaned_tool_result, carrying a BitAiOrphanedToolResultException) on the message, and the session logs it. Zero drops such a result at once; a negative value throws when the options are built."
                }
            ]
        }
    ];



    private readonly string[] suggestions =
    [
        "What can these components do?",
        "Show me streaming",
        "Explain render modes",
    ];


    private BitAiChat? sessionChat;
    private readonly BitAiChatSession markdownSession = new(AiDemoTransports.Markdown());

    private async Task AskFromCode()
    {
        await markdownSession.SubmitAsync("Where does Blazor run my code?");
    }

    private async Task FocusComposer()
    {
        if (sessionChat is not null) await sessionChat.FocusComposerAsync();
    }


    private bool hideSystemMessages = true;
    private readonly BitAiConversation history = CreateHistory();
    private readonly BitAiChatSessionOptions historyOptions = new() { AutoTitle = false, Timeout = TimeSpan.FromSeconds(30) };

    private static BitAiConversation CreateHistory()
    {
        var conversation = new BitAiConversation();

        conversation.AddMessage(BitAiRole.System, "You are the assistant of the bit BlazorUI docs.");
        conversation.AddMessage(BitAiRole.User, "Which package are the AI components in?");
        conversation.AddMessage(BitAiRole.Assistant, "In **Bit.BlazorUI.AI**, which builds on the core Bit.BlazorUI package.");

        return conversation;
    }


    private BitAiChat? templatesChat;

    private void NewTemplatesChat()
    {
        if (templatesChat is null) return;

        templatesChat.ActiveSession.Stop();
        templatesChat.ActiveConversation.Clear();
    }

    private async Task AskAboutRefunds()
    {
        if (templatesChat is null) return;

        await templatesChat.ActiveSession.SubmitAsync("How do refunds work?");
    }


    private BitAiChat? composerChat;
    private string? modelId = AiDemoCatalog.DefaultModelId;

    private void ClearComposerChat()
    {
        if (composerChat is null) return;

        composerChat.ActiveSession.Stop();
        composerChat.ActiveConversation.Clear();
    }


    private readonly BitAiChatSession guidedSession = new(AiDemoTransports.Echo());
    private readonly string[] guidedReplies = ["Track my order", "Change my address", "Talk to a person"];


    private bool allowAttachments = true;
    private bool allowDictation;
    private bool offerCommands = true;
    private string? rejectedFile;
    private readonly BitAiChatSession commandsSession = new(AiDemoInteractiveTransports.Commands());
    private IReadOnlyList<BitAiSlashCommand> commands = [];
    private readonly string[] commandSuggestions = ["Compare @roadmap.md with @pricing.xlsx", "Ask @priya about the launch date"];

    private readonly IReadOnlyList<BitAiMentionItem> mentions =
    [
        new("file-roadmap", "roadmap.md", "Product roadmap, updated Monday", BitIconName.Page),
        new("file-pricing", "pricing.xlsx", "Pricing model, three tiers", BitIconName.Page),
        new("user-priya", "priya", "Priya Raman, product lead", BitIconName.Contact),
        new("source-analytics", "analytics", "Usage analytics, last 30 days", BitIconName.Database),
    ];

    private void HandleAttachmentRejected(BitAiAttachmentRejection rejection)
    {
        rejectedFile = $"{rejection.FileName} ({rejection.Reason})";
    }


    private string? lastSubmission;
    private readonly BitAiChatSession submitSession = new(AiDemoTransports.Echo());

    private async Task HandleSubmit(BitAiPromptSubmission submission)
    {
        lastSubmission = $"\"{submission.Text}\" with {submission.Attachments.Count} attachment(s)";

        // Upload the attachments to your own storage here, or add what the model should know - this adds the page.
        await submitSession.SubmitAsync($"[asked on the AiChat page] {submission.Text}", submission.Attachments);
    }


    private readonly BitAiChatSession templateSession = new(AiDemoTransports.Echo());


    private string? lastEvent;
    private readonly BitAiChatSession citedSession = new(AiDemoContentTransports.Cited());
    private readonly string[] citedSuggestions = ["What happens to my state when the circuit drops?"];

    private void HandleCitationClick(BitAiCitation citation)
    {
        lastEvent = $"Citation [{citation.Number}] of \"{citation.Source.Title}\"";
    }

    private void HandleSourceClick(BitAiCitationSource source)
    {
        lastEvent = $"Source \"{source.Title}\" ({source.Url})";
    }

    private void HandleFeedback(BitAiMessageFeedback feedback)
    {
        lastEvent = $"Feedback {feedback.Feedback} on message {feedback.Message.MessageId}";
    }


    private readonly BitAiChatSession reasoningSession = new(AiDemoTransports.Reasoning());
    private readonly BitAiUiOptions uiOptions = new() { CollapseReasoning = false, ShowTimestamps = true, ShowUsage = true };
    private readonly string[] reasoningSuggestions = ["How long does a round trip to the model take?"];


    private bool isDisabled = true;
    private readonly BitAiConversation disabledHistory = CreateHistory();


    private readonly BitAiChatParams[] chatParams =
    [
        new()
        {
            EmptyTitle = "Ask the docs",
            EmptyDescription = "Both chats take this heading and line from the BitParams around them.",
            Placeholder = "Ask about a component...",
            AllowAttachments = false,
        }
    ];


    private bool keepReadingAloud;
    private readonly BitAiChatSession readAloudSession = new(AiDemoTransports.Echo());
    private readonly string[] readAloudSuggestions = ["Read this sentence aloud to me, please.", "Say something short."];

    // The stand-ins for the app's speech services: a voiceless tone about as long as the reply, and a transcriber that
    // only says what it was handed.
    private Task<BitAiSpeechAudio?> SynthesizeAsync(BitAiMessage reply, CancellationToken cancellationToken) =>
        AiDemoSpeech.SynthesizeAsync(reply.GetText(), cancellationToken);

    private static async Task<string?> DescribeRecordingAsync(Stream audio, string contentType, CancellationToken cancellationToken)
    {
        await Task.Delay(600, cancellationToken);

        return $"(a {audio.Length:N0}-byte {contentType} recording, which a real app sends to its speech-to-text)";
    }


    private readonly string[] rtlSuggestions = ["این کامپوننت‌ها چه کارهایی می‌کنند؟", "استریم را نشانم بده"];



    protected override Task OnInitAsync()
    {
        commands =
        [
            new("summarize", "Summarize the conversation so far", BitIconName.BulletedList)
            {
                Template = "Summarize the conversation so far in three bullet points.",
            },
            new("clear", "Start over with an empty conversation", BitIconName.Delete)
            {
                Handler = () =>
                {
                    commandsSession.Stop();
                    commandsSession.Conversation.Clear();
                    return Task.CompletedTask;
                },
            },
        ];

        return base.OnInitAsync();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        // The sessions this page created are its own to end; the chats dispose only the ones they created themselves.
        await markdownSession.DisposeAsync();
        await guidedSession.DisposeAsync();
        await commandsSession.DisposeAsync();
        await submitSession.DisposeAsync();
        await templateSession.DisposeAsync();
        await citedSession.DisposeAsync();
        await reasoningSession.DisposeAsync();
        await readAloudSession.DisposeAsync();

        await base.DisposeAsync(disposing);
    }
}
