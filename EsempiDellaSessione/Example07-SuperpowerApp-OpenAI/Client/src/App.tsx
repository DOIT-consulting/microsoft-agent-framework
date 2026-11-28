import React, { useState, useMemo, useRef, useEffect, ReactElement } from 'react';
import { HttpAgent, Message } from '@ag-ui/client';
import { ApproveTrip } from './components/ApproveTrip';
import { ConfirmCheckout } from './components/ConfirmCheckout';
import { SuccessfulCompletion } from './components/SuccessfulCompletion';
import { FailedCompletion } from './components/FailedCompletion';
import './App.css';

const MessageType = {
  ApproveTripSuggestionRequest: 'ApproveTripSuggestionRequest',
  ApproveTripSuggestionResponse: 'ApproveTripSuggestionResponse',
  ConfirmCheckoutRequest: 'ConfirmCheckoutRequest',
  ConfirmCheckoutResponse: 'ConfirmCheckoutResponse',
  SuccessfulCompletionOutput: 'successful-completion-output',
  FailedCompletionOutput: 'failed-completion-output',
} as const;

export function App() {
  const [chatElements, setChatElements] = useState<ReactElement[]>([]);
  const [input, setInput] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [hasInteractionStarted, setHasInteractionStarted] = useState(false);

  const messagesEndRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [chatElements, isLoading]);

  // Connect to Microsoft Agent Framework via AG-UI SSE endpoint
  const agent = useMemo(() => new HttpAgent({
    url: 'http://localhost:5050/aspNetSessionReactAgUi',
    fetch: async (url, init) => {
      if (init?.body && typeof init.body === 'string') {
        try {
          const parsed = JSON.parse(init.body);
          if (Array.isArray(parsed.messages)) {
            parsed.messages = parsed.messages.filter((m: any) => m.role !== 'reasoning');
            init.body = JSON.stringify(parsed);
          }
        } catch { }
      }
      return fetch(url, init);
    }
  }), []);

  return (
    <div className="minimal-layout">
      {/* Left panel: Prompt input & actions */}
      <div className="left-panel">
        <textarea
          className="prompt-box"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          disabled={hasInteractionStarted}
          onKeyDown={e => e.ctrlKey && e.key === "Enter" ? startInteraction() : void(0)}
          autoFocus
        />

        <div className="buttons-bar">
          <button
            type="button"
            className="btn-submit"
            onClick={_ => startInteraction()}
            disabled={hasInteractionStarted || !input.trim()}
          >
            <img src="/icons/up.svg" />
          </button>
        </div>
      </div>

      {/* Right panel: AG-UI live message stream */}
      <div className="right-panel">
        <div className="chat-messages">
        {chatElements}
        </div>
        {isLoading ? <div className="loader"></div> : <></>}
      </div>
    </div>
  );

  async function startInteraction() {
    await runAgent({
      id: crypto.randomUUID(),
      role: 'user',
      content: input
    });
  }

  async function runAgent(message: Message) {
    setHasInteractionStarted(true);
    setIsLoading(true);

    agent.setMessages([message]);
    
    try {
      const agentParameters = undefined;
      await agent.runAgent(agentParameters, {
        onTextMessageContentEvent,
        onTextMessageEndEvent,
        onToolCallStartEvent,
        onCustomEvent,
        onRunFinishedEvent,
        onRunFailed
      });
    } catch (error) {
      console.error(error);
      setHasInteractionStarted(false);
      setInput('');
      agent.setMessages([]);
    } finally {
      setIsLoading(false);
    }
  };

  async function approveTripSuggestionIndex(tripSuggestionIndex: number, toolCallId: string) {
    await runAgent({
      id: crypto.randomUUID(),
      role: 'tool',
      toolCallId,
      content: JSON.stringify({ type: MessageType.ApproveTripSuggestionResponse, tripSuggestionIndex }),
    });
  }

  async function confirmCheckout(confirmed: boolean, toolCallId: string) {
    await runAgent({
      id: crypto.randomUUID(),
      role: 'tool',
      toolCallId,
      content: JSON.stringify({ type: MessageType.ConfirmCheckoutResponse, confirmed }),
    });
  }
  
  function onToolCallStartEvent(params: any) {
    const toolCallId = params?.event?.toolCallId;
    const toolName = params?.event?.toolCallName;
    const value = params?.event?.rawEvent?.contents?.pop()?.arguments?.data?.value;
    console.log('TOOL CALL START EVENT', toolCallId, toolName, value);

    if (!toolCallId) {
      console.error(`Tool call '${toolName}' arrived without and ID`);
      return;
    }

    handleMessage(toolName, value, toolCallId);
  }

  function handleMessage(name: string, value: any, toolCallId: string = '')
  {
    switch (name)
    {
      case MessageType.ApproveTripSuggestionRequest:
        addChatElement(
          <ApproveTrip
            key={crypto.randomUUID()}
            suggestions={value.suggestions}
            onApproveTripSuggestionIndex={index => approveTripSuggestionIndex(index, toolCallId)} />);
        return;

      case MessageType.ConfirmCheckoutRequest:
        addChatElement(
          <ConfirmCheckout
            key={crypto.randomUUID()}
            request={value}
            onConfirmCheckout={confirmed => confirmCheckout(confirmed, toolCallId)} />);
        return;

      case MessageType.SuccessfulCompletionOutput:
        addChatElement(
          <SuccessfulCompletion
            key={crypto.randomUUID()}
            receipt={value} />);
        return;

      case MessageType.FailedCompletionOutput:
        addChatElement(
          <FailedCompletion
            key={crypto.randomUUID()}
            error={value.error} />)
    }
  }

  function onTextMessageContentEvent(params: any) {
    const delta = params?.event?.delta || '';
    const buffer = params?.textMessageBuffer;
    console.log('TEXT MESSAGE CONTENT EVENT', delta, buffer);
  }

  function onTextMessageEndEvent(params: any) {
    console.log('TEXT MESSAGE END EVENT', params);
  }

  function onCustomEvent(params: any) {
    const eventName = params?.event?.name;
    const eventValue = params?.event?.value;
    console.log('CUSTOM EVENT', params, eventName, eventValue);
    if (!eventName) {
      return;
    }

    handleMessage(eventName, eventValue);
  }

  function onRunFinishedEvent(params: any) {
    console.log('RUN FINISHED');
  }

  function onRunFailed({ error }: { error: Error }) {
    console.error('AG-UI error:', error);
  }
  
  function addChatElement(chatElement: ReactElement) {
    setChatElements(chatElements => [...chatElements, chatElement]);
  }
}

export default App;
