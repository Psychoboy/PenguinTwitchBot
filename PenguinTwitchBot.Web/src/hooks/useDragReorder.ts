import { useRef, useState, type DragEvent } from 'react';

export function reorderList<T>(items: readonly T[], fromIndex: number, toIndex: number): T[] {
  if (
    fromIndex === toIndex ||
    fromIndex < 0 ||
    toIndex < 0 ||
    fromIndex >= items.length ||
    toIndex >= items.length
  ) {
    return [...items];
  }

  const next = [...items];
  const [moved] = next.splice(fromIndex, 1);
  next.splice(toIndex, 0, moved);
  return next;
}

export function useDragReorder<T>(
  items: readonly T[],
  onReorder: (nextItems: T[]) => void,
  disabled = false
) {
  const [dragIndex, setDragIndex] = useState<number | null>(null);
  const [overIndex, setOverIndex] = useState<number | null>(null);
  const handleArmedIndexRef = useRef<number | null>(null);

  const armHandle = (index: number) => {
    if (!disabled) {
      handleArmedIndexRef.current = index;
    }
  };

  const disarmHandle = () => {
    handleArmedIndexRef.current = null;
  };

  const getItemProps = (index: number) => ({
    draggable: !disabled,
    onDragStart: (event: DragEvent<HTMLElement>) => {
      if (disabled || handleArmedIndexRef.current !== index) {
        event.preventDefault();
        return;
      }
      event.dataTransfer.effectAllowed = 'move';
      event.dataTransfer.setData('text/plain', String(index));
      setDragIndex(index);
      setOverIndex(index);
    },
    onDragOver: (event: DragEvent<HTMLElement>) => {
      if (disabled || dragIndex === null) return;
      event.preventDefault();
      event.dataTransfer.dropEffect = 'move';
      if (overIndex !== index) {
        setOverIndex(index);
      }
    },
    onDrop: (event: DragEvent<HTMLElement>) => {
      event.preventDefault();
      if (disabled || dragIndex === null) return;
      if (dragIndex !== index) {
        onReorder(reorderList(items, dragIndex, index));
      }
      setDragIndex(null);
      setOverIndex(null);
      handleArmedIndexRef.current = null;
    },
    onDragEnd: () => {
      setDragIndex(null);
      setOverIndex(null);
      handleArmedIndexRef.current = null;
    },
    'data-dragging': dragIndex === index ? 'true' : undefined,
    'data-drag-over': dragIndex !== null && dragIndex !== index && overIndex === index ? 'true' : undefined,
  });

  const getHandleProps = (index: number) => ({
    onMouseDown: () => armHandle(index),
    onMouseUp: disarmHandle,
    onTouchStart: () => armHandle(index),
    style: { cursor: disabled ? 'not-allowed' : 'grab', display: 'inline-flex', alignItems: 'center' },
    title: 'Drag to reorder',
  });

  return {
    dragIndex,
    overIndex,
    getItemProps,
    getHandleProps,
  };
}
