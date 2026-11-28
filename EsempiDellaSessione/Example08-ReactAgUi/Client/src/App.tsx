import React, { useState, useMemo, useRef, useEffect } from 'react';
import { HttpAgent } from '@ag-ui/client';
import './App.css';

interface UiMessage {
  role: 'user' | 'assistant';
  content: string;
}

export function App() {
  const [messages, setMessages] = useState<UiMessage[]>([]);
  const [input, setInput] = useState('');
  const [isLoading, setIsLoading] = useState(false);

  const messagesEndRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages, isLoading]);

  // HttpAgent instance pointing to the ASP.NET Core AG-UI endpoint
  const agent = useMemo(() => new HttpAgent({
    url: 'http://localhost:5050/aspNetSessionReactAgUi',
    fetch: async (url, init) => {
      if (init && init.body && typeof init.body === 'string') {
        try {
          const parsed = JSON.parse(init.body);
          if (Array.isArray(parsed.messages)) {
            parsed.messages = parsed.messages.filter((m: any) => m.role !== 'reasoning');
            init.body = JSON.stringify(parsed);
          }
        } catch {}
      }
      return fetch(url, init);
    }
  }), []);

  const handleSend = async () => {
    if (!input.trim() || isLoading) return;

    const userText = input.trim();
    setInput('');
    setIsLoading(true);

    setMessages((prev) => [...prev, { role: 'user', content: userText }]);
    setMessages((prev) => [...prev, { role: 'assistant', content: '' }]);

    try {
      if (Array.isArray((agent as any).messages)) {
        (agent as any).messages = (agent as any).messages.filter((m: any) => m.role !== 'reasoning');
      }

      agent.addMessage({
        id: crypto.randomUUID(),
        role: 'user',
        content: userText
      });

      let accumulated = '';

      await agent.runAgent(undefined, {
        onTextMessageContentEvent: ({ textMessageBuffer }) => {
          accumulated = textMessageBuffer;
          setMessages((prev) => {
            const copy = [...prev];
            copy[copy.length - 1] = { role: 'assistant', content: accumulated };
            return copy;
          });
        },
        onRunFailed: ({ error }: { error: Error }) => {
          console.error('AG-UI error:', error);
          setMessages((prev) => {
            const copy = [...prev];
            copy[copy.length - 1] = { role: 'assistant', content: 'Communication error with server.' };
            return copy;
          });
        }
      });
    } catch (err: unknown) {
      console.error(err);
    } finally {
      setIsLoading(false);
    }
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault();
      handleSend();
    }
  };

  const handleClear = () => {
    setMessages([]);
    setInput('');
    if ((agent as any).messages) {
      (agent as any).messages = [];
    }
  };

  return (
    <div className="minimal-layout">
      {/* Left side: Pure text area and send action */}
      <div className="left-panel">
        <textarea
          className="prompt-box"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={handleKeyDown}
          placeholder="Type your message here..."
          disabled={isLoading}
          autoFocus
        />

        <div className="buttons-bar">
          <button
            type="button"
            className="btn-submit"
            onClick={handleSend}
            disabled={isLoading || !input.trim()}
          >
            {isLoading ? '...' : 'Send'}
          </button>
          {messages.length > 0 && (
            <button
              type="button"
              className="btn-clear"
              onClick={handleClear}
              disabled={isLoading}
            >
              Reset
            </button>
          )}
        </div>
      </div>

      {/* Right side: Pure chat stream */}
      <div className="right-panel">
        <div className="chat-messages">
          {messages.map((m, idx) => (
            <div key={idx} className={`chat-bubble ${m.role}`}>
              <div className="chat-text">
                {m.content || (isLoading && idx === messages.length - 1 ? (
                  <span className="dot-typing">...</span>
                ) : '')}
              </div>
            </div>
          ))}
          <div ref={messagesEndRef} />
        </div>
      </div>
    </div>
  );
}

export default App;
