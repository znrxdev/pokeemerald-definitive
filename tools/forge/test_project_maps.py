import unittest

from project_maps import ForgeError, validate_connections


def sample_map(name, passable):
    cells = [dict(X=x, Y=y, Collision=int((x,y) not in passable), Elevation=3)
             for y in range(3) for x in range(3)]
    return dict(Name=name, Width=3, Height=3, Cells=cells, Header=dict(connections=[]))


class ProjectConnectionTests(unittest.TestCase):
    def setUp(self):
        self.maps = {
            'EAST': sample_map('East', {(0,2)}),
            'TRAIL': sample_map('Trail', {(2,2),(1,2),(1,1),(1,0)}),
            'NORTH': sample_map('North', {(1,2)}),
        }
        self.maps['EAST']['Header']['connections'] = [dict(map='OLD', direction='left', offset=8)]
        self.links = [
            dict(Source='EAST', SourceName='East', Destination='TRAIL', Direction='left', Offset=0, Replaces='OLD'),
            dict(Source='TRAIL', SourceName='Trail', Destination='EAST', Direction='right', Offset=0, Replaces=None),
            dict(Source='TRAIL', SourceName='Trail', Destination='NORTH', Direction='up', Offset=0, Replaces=None),
            dict(Source='NORTH', SourceName='North', Destination='TRAIL', Direction='down', Offset=0, Replaces=None),
        ]

    def test_two_passable_seams_and_a_reciprocal_route(self):
        ports = validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})
        self.assertEqual([[(0,2)],[(2,2)],[(1,0)],[(1,2)]], [port['Cells'] for port in ports])

    def test_inconsistent_reverse_offset_cannot_be_published(self):
        self.links[1]['Offset'] = 1
        with self.assertRaisesRegex(ForgeError, 'reciprocal'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_facing_edges_with_no_walkable_overlap_are_rejected(self):
        self.maps['NORTH']['Cells'][7]['Collision'] = 1
        with self.assertRaisesRegex(ForgeError, 'walkable overlap'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_individually_open_but_disconnected_entrances_are_rejected(self):
        self.maps['TRAIL']['Cells'][4]['Collision'] = 1
        with self.assertRaisesRegex(ForgeError, 'no path'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})

    def test_previously_declared_destination_must_match(self):
        self.links[0]['Replaces'] = 'DIFFERENT'
        with self.assertRaisesRegex(ForgeError, 'previous edge changed'):
            validate_connections(dict(Links=self.links), self.maps, {'TRAIL'})


if __name__ == '__main__':
    unittest.main()
