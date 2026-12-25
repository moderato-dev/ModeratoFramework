import {
  Button,
  Card,
  Checkbox,
  Grid,
  PageHeader,
  Select,
  Stack,
  Switch,
  Text,
  TextField,
} from '@moderato-dev/ui-contracts/components';

const nothing = () => undefined;

/** Fields, errors and every kind of button on cards. */
export function EditScreen() {
  return (
    <Stack gap="lg">
      <PageHeader title="Hamlet" description="Main hall, 3 May, 20:00" />
      <Grid minColumnWidth="lg">
        <Card title="Performance">
          <TextField name="title" label="Title" value="Hamlet" onChange={nothing} isRequired />
          <TextField
            name="price"
            label="Price"
            description="In euro, VAT included."
            value="-5"
            onChange={nothing}
            error="The price is at least 0."
          />
          <Select
            name="hall"
            label="Hall"
            value="main"
            onChange={nothing}
            options={[{ value: 'main', label: 'Main hall' }]}
          />
        </Card>
        <Card title="Sale">
          <Checkbox name="reduced" label="Reduced price" isSelected onChange={nothing} />
          <Switch name="online" label="Sell online" isSelected onChange={nothing} />
          <Text tone="muted">Visitors pay within fifteen minutes.</Text>
          <TextField name="code" label="Code" value="HAM-0305" onChange={nothing} isDisabled />
        </Card>
      </Grid>
      <Stack direction="row" gap="sm" wrap>
        <Button variant="primary">Save</Button>
        <Button>Cancel</Button>
        <Button variant="ghost">Preview</Button>
        <Button variant="danger">Delete</Button>
        <Button isDisabled>Publish</Button>
      </Stack>
    </Stack>
  );
}
