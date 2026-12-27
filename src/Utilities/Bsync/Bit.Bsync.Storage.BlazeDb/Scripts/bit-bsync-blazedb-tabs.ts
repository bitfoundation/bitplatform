// The channel between the tabs sharing an account's BlazeDb database in Bsync's multi-tab mode: a follower's write for
// the writer tab and its answer, the writer's "changed" notices and the sessions' peer signals, each a JSON string. All
// protocol logic stays in .NET; this module only carries the messages. It also keeps the Web Lock that says a tab has the
// database open: shared by the tabs that do, exclusive while its key is changed.
//
// Channels are keyed by a handle the caller chooses, not by the channel name: a BroadcastChannel object never receives
// what it posts itself, and every other object of that name - in this document or another - does.

const channels = new Map<string, BroadcastChannel>();
const holds = new Map<string, () => Promise<void>>();

// Takes the lock if it is free for this mode and says whether it was; held until release, or until the page is gone.
export function hold(handle: string, name: string, exclusive: boolean): Promise<boolean> {
  return new Promise<boolean>((resolve, reject) => {
    const ended: Promise<unknown> = navigator.locks.request(name, { ifAvailable: true, mode: exclusive ? "exclusive" : "shared" }, lock => {
      if (!lock) {
        resolve(false);
        return;
      }

      return new Promise<void>(end => {
        holds.set(handle, async () => {
          end();
          await ended;
        });
        resolve(true);
      });
    });
    ended.catch(reject);
  });
}

// Resolves once the browser has let the lock go, so the next request for it finds it free.
export async function release(handle: string): Promise<void> {
  const end = holds.get(handle);
  holds.delete(handle);
  await end?.();
}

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
