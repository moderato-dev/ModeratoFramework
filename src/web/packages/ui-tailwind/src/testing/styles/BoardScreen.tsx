import type { BoardCard } from '@moderato-dev/ui-contracts';
import {
  Board,
  Button,
  Dialog,
  PageHeader,
  Stack,
  StatusBadge,
  TextField,
} from '@moderato-dev/ui-contracts/components';

const nothing = () => undefined;

const cards: BoardCard[] = [
  { id: 'seats', label: 'Number the seats', columnId: 'todo', rowId: 'may' },
  { id: 'poster', label: 'Print the poster', columnId: 'todo', rowId: 'june' },
  {
    id: 'light',
    label: 'Light plan',
    columnId: 'doing',
    rowId: 'may',
    detail: <StatusBadge kind="running">Running</StatusBadge>,
  },
  { id: 'crew', label: 'Book the crew', columnId: 'done', rowId: 'may', detail: 'An Peeters' },
];

/** A board, and with `dialog` a dialog on top of it. */
export function BoardScreen({ dialog = false }: { dialog?: boolean }) {
  return (
    <Stack gap="lg">
      <PageHeader title="Preparation" actions={<Button variant="primary">New task</Button>} />
      <Board
        aria-label="Preparation"
        columns={[
          { id: 'todo', label: 'To do' },
          { id: 'doing', label: 'Doing' },
          { id: 'done', label: 'Done' },
        ]}
        rows={[
          { id: 'may', label: 'May' },
          { id: 'june', label: 'June' },
        ]}
        cards={cards}
        onMove={() => Promise.resolve()}
      />
      <Dialog
        isOpen={dialog}
        onOpenChange={nothing}
        title="New task"
        actions={
          <>
            <Button>Cancel</Button>
            <Button variant="primary">Add</Button>
          </>
        }
      >
        <TextField name="task" label="Task" value="" onChange={nothing} />
      </Dialog>
    </Stack>
  );
}
