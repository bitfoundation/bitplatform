// The channel between the tabs sharing an account's BlazeDb database in Bsync's multi-tab mode: a follower's write for
// the writer tab and its answer, the writer's "changed" notices and the sessions' peer signals, each a JSON string. All
// protocol logic stays in .NET; this module only carries the messages.
//
// Channels are keyed by a handle the caller chooses, not by the channel name: a BroadcastChannel object never receives
// what it posts itself, and every other object of that name - in this document or another - does.

const channels = new Map<string, BroadcastChannel>();

export function open(handle: string, channelName: string, onMessage: (json: string) => void): void {
  close(handle);
  const channel = new BroadcastChannel(channelName);
  channel.onmessage = (event: MessageEvent) => {
    if (typeof event.data === "string") {
      onMessage(event.data);
    }
  };
  channels.set(handle, channel);
}

export function post(handle: string, json: string): void {
  channels.get(handle)?.postMessage(json);
}

export function close(handle: string): void {
  const channel = channels.get(handle);
  if (channel) {
    channel.onmessage = null;
    channel.close();
    channels.delete(handle);
  }
}
